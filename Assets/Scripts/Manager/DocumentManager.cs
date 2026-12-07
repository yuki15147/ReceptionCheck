using System;
using System.Collections.Generic;
using System.Collections;
using UnityEngine;
using System.Linq;

public class DocumentManager : MonoBehaviour
{
    [Header("書類のPrefab")]
    public GameObject businessCardPrefab;
    public GameObject employeeIDCardPrefab;
    public GameObject workOrderPrefab;
    [Tooltip("受付票（ロビーに着いた時刻が書かれた票）。未設定なら出さない")]
    public GameObject arrivalTicketPrefab;
    public GameObject memoPrefab;

    [Header("配置の親と基準")]
    [Tooltip("書類が生成される全画面の親")]
    public Transform documentParent;
    [Tooltip("左側プレハブ内にあるデスクのRectTransform")]
    public RectTransform miniDeskTarget;

    [Header("演出設定")]
    [Tooltip("スライドにかかる時間（秒）")]
    public float animationDuration = 0.4f;
    [Tooltip("画面のどれくらい上から降ってくるか（ピクセル）")]
    public float slotOffsetY = 80f;

    [Header("左側ストック（アイコン）配置設定")]
    [Tooltip("DragDocのborderRatioと同じ値にする"), Range(0f, 1f)]
    public float miniDeskRatio = 0.3f;
    [Tooltip("書類が複数ある時の間隔（アイコンなので小さめでOK）")]
    public float iconSpacing = 120f;

    // 現在の書類
    [HideInInspector] public List<DocumentItemBase> currentDocumentItems = new List<DocumentItemBase>();
    // 実際に机に出した書類の履歴
    [HideInInspector] public List<DocumentType> submittedDocumentTypes = new List<DocumentType>();

    [HideInInspector] public List<MemoUI> permanentMemoList = new List<MemoUI>();

    [HideInInspector] public BadgeColor lastReturnedBadgeColor = BadgeColor.None;

    // 今の客に、入館証以外の書類を1枚でも返したか（入館証を引っ込めた時に、判定へ進めてよいかを見るため）
    private bool hasReturnedVisitorDocument = false;

    // 今の客が提出した書類の照合値の記録（返却して書類が消えた後も矛盾判定に使う）
    private List<(InspectCategory category, string value)> submittedInspectValues = new List<(InspectCategory, string)>();
    public IReadOnlyList<(InspectCategory category, string value)> SubmittedInspectValues => submittedInspectValues;

    // メモから出てくる時のスライド時間（秒）
    private const float MemoSlideDuration = 0.4f;
    // シュレッダーに吸い込まれる時間（秒）
    private const float ShredDuration = 0.35f;

    public void SpawnInitialDocuments(VisitorInfo visitor)
    {
        // 初期化
        ResetReturnData();
        hasReturnedVisitorDocument = false;
        // 履歴をリセット
        submittedDocumentTypes.Clear();
        submittedInspectValues.Clear();

        var initialDocs = (visitor.documents != null)
            ? visitor.documents.Where(d => !d.isHidden).ToList()
            : new List<DocumentReference>();

        // 受付票は書類を持たない客（VIPなど）にも、最後の1枚として必ず添える
        DailySchedule schedule = ServiceLocator.Instance.visitorManager.CurrentSchedule;
        bool hasTicket = arrivalTicketPrefab != null && schedule != null;
        int totalCount = initialDocs.Count + (hasTicket ? 1 : 0);
        if (totalCount == 0)
        {
            return;
        }

        // UnityのLayoutGroupの計算遅れを強制的に直す
        Canvas.ForceUpdateCanvases();

        Vector2 deskCenter = GetMiniDeskCenter();

        // 書類を並べる
        float startX = deskCenter.x - ((totalCount - 1) * iconSpacing) / 2f;

        int spawnedCount = 0;

        foreach (var docRef in initialDocs)
        {
            DocumentItemBase spawnedItem = InstantiateDocumentByRef(visitor, docRef);
            if (spawnedItem == null)
            {
                continue;
            }

            RegisterSubmittedDocument(spawnedItem, docRef.docType);

            // 計算したターゲット位置へ
            Vector2 targetPos = new Vector2(startX + (spawnedCount * iconSpacing), deskCenter.y);
            float delay = spawnedCount * 0.2f;

            StartCoroutine(AnimateDocumentIn(spawnedItem.GetComponent<RectTransform>(), targetPos, delay));
            spawnedCount++;
        }

        if (hasTicket)
        {
            // 受付票は客の書類ではないので、提出履歴（ルール・矛盾の判定用）には載せず、片付け用のリストにだけ入れる
            ArrivalTicketUI ticket = CreateArrivalTicket(schedule.arrivalTimeMins);
            currentDocumentItems.Add(ticket);

            Vector2 targetPos = new Vector2(startX + (spawnedCount * iconSpacing), deskCenter.y);
            StartCoroutine(AnimateDocumentIn(ticket.GetComponent<RectTransform>(), targetPos, spawnedCount * 0.2f));
        }
    }

    // 尋問後に呼ばれる「後出し書類」の生成処理
    public void SpawnHiddenDocument(VisitorInfo visitor, DocumentType targetDocType)
    {
        // 指定されたタイプで、かつ隠し持っていた書類を探す
        var hiddenDocRef = visitor.documents.FirstOrDefault(d => d.docType == targetDocType && d.isHidden);
        if (hiddenDocRef.docType == DocumentType.None)
        {
            return;
        }

        Debug.Log($"後出し書類 {targetDocType} が提出されました！");

        DocumentItemBase spawnedItem = InstantiateDocumentByRef(visitor, hiddenDocRef);
        if (spawnedItem == null)
        {
            return;
        }

        RegisterSubmittedDocument(spawnedItem, targetDocType);

        // デスクの中心に1枚だけ、遅延なしで落とす
        StartCoroutine(AnimateDocumentIn(spawnedItem.GetComponent<RectTransform>(), GetMiniDeskCenter(), 0f));
    }

    // 机に出した書類を管理リストと提出履歴に登録する
    private void RegisterSubmittedDocument(DocumentItemBase item, DocumentType docType)
    {
        currentDocumentItems.Add(item);
        if (!submittedDocumentTypes.Contains(docType))
        {
            submittedDocumentTypes.Add(docType);
        }

        // 書類は返却後に破棄されるので、照合値をこの時点で控えておく
        foreach (InspectCategory category in Enum.GetValues(typeof(InspectCategory)))
        {
            string value = item.GetInspectValue(category);
            if (category != InspectCategory.None && !string.IsNullOrEmpty(value))
            {
                submittedInspectValues.Add((category, value));
            }
        }
    }

    // 書類の種類に応じてプレハブを生成する
    private DocumentItemBase InstantiateDocumentByRef(VisitorInfo visitor, DocumentReference docRef)
    {
        switch (docRef.docType)
        {
            case DocumentType.BusinessCard:
                var businessCardData = visitor.GetDocumentDetail<BusinessCardDetail>(DocumentType.BusinessCard);
                return CreateBusinessCard(businessCardData);
            case DocumentType.EmployeeIDCard:
                var employeeIDCardData = visitor.GetDocumentDetail<EmployeeIDCardDetail>(DocumentType.EmployeeIDCard);
                return CreateEmployeeIDCard(employeeIDCardData);
            case DocumentType.WorkOrder:
                var workOrderData = visitor.GetDocumentDetail<WorkOrderDetail>(DocumentType.WorkOrder);
                return CreateWorkOrder(workOrderData);
            default:
                return null;
        }
    }

    public void ResetReturnData()
    {
        lastReturnedBadgeColor = BadgeColor.None;
    }

    //-----------------------------------------------------
    // メモの照会
    //-----------------------------------------------------

    // 指定した客を対象にした、その日に有効なメモが机にあるか
    public bool HasActiveMemo(string visitorName, int day)
    {
        return permanentMemoList.Exists(m =>
            m.memoDetail.targetVisitorName == visitorName &&
            m.memoDetail.IsActiveOn(day));
    }

    // 上記に加えて、メモの効果の種類も指定して探す
    public bool HasActiveMemo(string visitorName, int day, MemoEffectType effectType)
    {
        return permanentMemoList.Exists(m =>
            m.memoDetail.effectType == effectType &&
            m.memoDetail.targetVisitorName == visitorName &&
            m.memoDetail.IsActiveOn(day));
    }

    //-----------------------------------------------------
    // 削除
    //-----------------------------------------------------

    public void ClearDocument()
    {
        // 通常の書類リストを処理（今まで通り消す）
        for (int i = currentDocumentItems.Count - 1; i >= 0; i--)
        {
            var item = currentDocumentItems[i];
            if (item != null)
            {
                // アニメーションして消す
                StartCoroutine(AnimateDocumentOut(item.GetComponent<RectTransform>(), item, i * 0.15f));
            }
        }
        currentDocumentItems.Clear();
    }

    public void ClearDocumentImmediate(bool clearMemo = false)
    {
        foreach (var item in currentDocumentItems)
        {
            if (item != null)
            {
                item.DestroyObject();
            }
        }
        currentDocumentItems.Clear();

        if (clearMemo)
        {
            foreach (var memo in permanentMemoList)
            {
                if (memo != null)
                {
                    memo.DestroyObject();
                }
            }
            permanentMemoList.Clear();
        }
    }

    // 指定されたメモをシュレッダーにかけて消去する
    public void ShredMemo(MemoUI memo, RectTransform shredderRect)
    {
        if (memo == null)
        {
            return;
        }

        // 管理リストから外す
        currentDocumentItems.Remove(memo);
        permanentMemoList.Remove(memo);

        // オブジェクトを破壊する
        StartCoroutine(AnimateShredding(memo, shredderRect));
    }

    // プレイヤーが手動で1枚の書類を返した時に呼ばれる
    public void ReturnSingleDocument(DocumentItemBase item)
    {
        if (item is GuestBadgeUI badge)
        {
            lastReturnedBadgeColor = badge.badgeColor;
        }
        else
        {
            hasReturnedVisitorDocument = true;
        }

        if (currentDocumentItems.Remove(item))
        {
            // 返却アニメーション中にプレイヤーが再び触れないようにする
            CanvasGroup group = item.GetComponent<CanvasGroup>();
            if (group != null)
            {
                group.blocksRaycasts = false;
            }

            SoundManager.Play(SeType.DocumentOut);

            // 遅延なし（0f）で即座に上へスライドアウトさせる
            StartCoroutine(AnimateDocumentOut(item.GetComponent<RectTransform>(), item, 0f));
        }

        CheckAllDocumentsReturned();
    }

    // 机の上の入館証を、渡さずに引っ込めた時に呼ばれる（BadgeDispenser から）
    // 書類をすべて返した後に入館証だけ机に残っていると、引っ込めても判定に進まず客が窓口に残ってしまうので、ここで判定を依頼する
    // ※まだ書類を1枚も返していない時は、ボタンの押し直しで追い返したことにならないように何もしない
    public void NotifyBadgeWithdrawn()
    {
        if (!hasReturnedVisitorDocument)
        {
            return;
        }
        CheckAllDocumentsReturned();
    }

    private void CheckAllDocumentsReturned()
    {
        // 返すべき書類がもう1枚も残っていなければ、JudgeManagerに判定を依頼する
        if (currentDocumentItems.Exists(doc => doc.IsReturnable))
        {
            return;
        }

        if (ServiceLocator.Instance.judgeManager != null)
        {
            ServiceLocator.Instance.judgeManager.CheckAndEvaluateReturn();
        }
    }

    //-----------------------------------------------------
    // セーブ・ロード
    //-----------------------------------------------------

    // 机の上に残っているメモをセーブデータに書き込む
    public void SaveTo(SaveData data)
    {
        data.memos.Clear();
        foreach (var memo in permanentMemoList)
        {
            if (memo != null && memo.memoDetail != null)
            {
                data.memos.Add(new SavedMemo()
                {
                    callerName = memo.CallerName,
                    memoId = memo.memoDetail.memoId,
                });
            }
        }
    }

    // セーブデータからメモを机の上に戻す（置いていた位置までは戻さない）
    public void LoadFrom(SaveData data)
    {
        ClearDocumentImmediate(true);

        // シーン読み込み直後はレイアウトの計算が済んでいないことがあるので、机の位置を確定させてから出す
        Canvas.ForceUpdateCanvases();

        foreach (var memo in data.memos)
        {
            CreateMemo(memo.callerName, memo.memoId);
        }
    }

    //-----------------------------------------------------
    // 座標計算
    //-----------------------------------------------------

    // ミニデスクの中心位置を、documentParent の座標系で返す
    private Vector2 GetMiniDeskCenter()
    {
        Vector3 worldCenter = miniDeskTarget.TransformPoint(miniDeskTarget.rect.center);
        return documentParent.InverseTransformPoint(worldCenter);
    }

    // 客が書類を出し入れする座標（ミニデスクの上端より少し上）を割り出す
    private Vector2 GetVisitorSlotPosition()
    {
        if (miniDeskTarget == null)
        {
            return Vector2.zero;
        }

        float halfHeight = miniDeskTarget.rect.height * 0.5f;
        Vector3 worldTop = miniDeskTarget.TransformPoint(new Vector2(miniDeskTarget.rect.center.x, miniDeskTarget.rect.center.y + halfHeight));
        Vector2 localTop = documentParent.InverseTransformPoint(worldTop);

        return new Vector2(localTop.x, localTop.y + slotOffsetY);
    }

    //-----------------------------------------------------
    // 演出関連
    //-----------------------------------------------------

    // だんだんゆっくり（Ease Out Cubic）
    private static float EaseOutCubic(float t)
    {
        return 1f - Mathf.Pow(1f - t, 3);
    }

    // だんだん速く（Ease In Cubic）
    private static float EaseInCubic(float t)
    {
        return t * t * t;
    }

    // start から target へ、指定のイージングで移動させる共通処理
    private IEnumerator AnimateMove(RectTransform rect, Vector2 startPos, Vector2 targetPos, float duration, Func<float, float> easing)
    {
        rect.localPosition = startPos;

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = easing(elapsed / duration);

            // 移動中に書類が破棄されたら終了
            if (rect == null)
            {
                yield break;
            }
            rect.localPosition = Vector2.Lerp(startPos, targetPos, t);
            yield return null;
        }

        if (rect != null)
        {
            rect.localPosition = targetPos;
        }
    }

    // 客から渡される時のアニメーション（上から下へ）
    private IEnumerator AnimateDocumentIn(RectTransform rect, Vector2 targetPos, float delay)
    {
        if (rect == null)
        {
            yield break;
        }

        // 2枚目以降は出番まで待つので、その間プレハブの位置（画面中央）に見えてしまわないよう、
        // 出てくる位置に移して隠しておく
        rect.localPosition = GetVisitorSlotPosition();

        if (delay > 0)
        {
            // ※CanvasGroup は DragDoc が Awake で追加している
            CanvasGroup group = rect.GetComponent<CanvasGroup>();
            if (group != null)
            {
                group.alpha = 0f;
            }

            yield return new WaitForSeconds(delay);

            if (rect == null)
            {
                yield break;
            }

            if (group != null)
            {
                group.alpha = 1f;
            }
        }

        // 1 枚ずつ出てくるので、動き始めに鳴らす
        SoundManager.Play(SeType.DocumentIn);
        yield return AnimateMove(rect, GetVisitorSlotPosition(), targetPos, animationDuration, EaseOutCubic);
    }

    // 画面下からスライドインさせるアニメーション（メモ用）
    private IEnumerator AnimateDocumentFromBottom(RectTransform rect, Vector2 targetPos)
    {
        if (rect == null)
        {
            yield break;
        }

        // スタート座標は、目標座標からさらに下（画面外）に設定
        Vector2 startPos = new Vector2(targetPos.x, targetPos.y - 1000f);

        yield return AnimateMove(rect, startPos, targetPos, MemoSlideDuration, EaseOutCubic);
    }

    // 客に返す時のアニメーション（下から上へ消えた後、DestroyObjectを呼ぶ）
    private IEnumerator AnimateDocumentOut(RectTransform rect, DocumentItemBase item, float delay)
    {
        if (delay > 0)
        {
            yield return new WaitForSeconds(delay);
        }

        if (rect != null)
        {
            yield return AnimateMove(rect, rect.localPosition, GetVisitorSlotPosition(), animationDuration, EaseInCubic);
        }

        // 画面外に消えきったら破棄
        if (item != null)
        {
            item.DestroyObject();
        }
    }

    // シュレッダーに吸い込まれるアニメーション
    private IEnumerator AnimateShredding(MemoUI memo, RectTransform shredderRect)
    {
        RectTransform memoRect = memo.GetComponent<RectTransform>();
        CanvasGroup canvasGroup = memo.GetComponent<CanvasGroup>(); // フェードアウト用

        float elapsed = 0f;

        // スタート地点と目標地点
        Vector3 startPos = memoRect.position;
        Vector3 targetPos = shredderRect.position;

        // スケール（縦方向だけ 0 に向かって潰していくことで「吸い込まれる」感を出す）
        Vector3 startScale = memoRect.localScale;
        Vector3 targetScale = new Vector3(startScale.x, 0f, startScale.z);

        SoundManager.Play(SeType.Shredder);

        while (elapsed < ShredDuration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / ShredDuration;

            // 始まりと終わりがゆっくりなイージング（SmoothStep）
            float smoothT = t * t * (3f - 2f * t);

            // 移動と変形を適用
            memoRect.position = Vector3.Lerp(startPos, targetPos, smoothT);
            memoRect.localScale = Vector3.Lerp(startScale, targetScale, smoothT);

            // だんだん透明にする
            if (canvasGroup != null)
            {
                canvasGroup.alpha = Mathf.Lerp(1f, 0f, smoothT);
            }

            yield return null;
        }

        // アニメーションが完全に終わったらオブジェクトを破壊
        Destroy(memo.gameObject);
    }

    //-----------------------------------------------------
    // 生成関連
    //-----------------------------------------------------
    private DocumentItemBase CreateBusinessCard(BusinessCardDetail detail)
    {
        GameObject cardObj = Instantiate(businessCardPrefab, documentParent);
        BusinessCardUI ui = cardObj.GetComponent<BusinessCardUI>();
        ui.SetData(detail);

        // 少し位置をズラして出す（重なり防止）
        cardObj.GetComponent<RectTransform>().anchoredPosition = new Vector2(-100, 0);

        return ui;
    }

    private DocumentItemBase CreateEmployeeIDCard(EmployeeIDCardDetail detail)
    {
        GameObject cardObj = Instantiate(employeeIDCardPrefab, documentParent);
        EmployeeIDCardUI ui = cardObj.GetComponent<EmployeeIDCardUI>();
        ui.SetData(detail);

        // 少し位置をズラして出す（重なり防止）
        cardObj.GetComponent<RectTransform>().anchoredPosition = new Vector2(-200, 0);

        return ui;
    }

    private ArrivalTicketUI CreateArrivalTicket(int arrivalTimeMins)
    {
        GameObject ticketObj = Instantiate(arrivalTicketPrefab, documentParent);
        ArrivalTicketUI ui = ticketObj.GetComponent<ArrivalTicketUI>();
        ui.SetData(arrivalTimeMins);

        return ui;
    }

    private DocumentItemBase CreateWorkOrder(WorkOrderDetail detail)
    {
        if (workOrderPrefab == null || detail == null)
        {
            Debug.LogWarning("作業依頼書のプレハブまたはデータが設定されていません！");
            return null;
        }

        GameObject orderObj = Instantiate(workOrderPrefab, documentParent);
        WorkOrderUI ui = orderObj.GetComponent<WorkOrderUI>();
        ui.SetData(detail);

        return ui;
    }

    public DocumentItemBase CreateMemo(string callerName, string memoId)
    {
        var memoMaster = ServiceLocator.Instance.masterDataManager.memoData;
        if (memoMaster == null)
        {
            return null;
        }

        MemoDetail memoData = memoMaster.GetMemo(memoId);
        if (memoData == null)
        {
            Debug.LogWarning($"メモID: {memoId} がマスターデータに見つかりません！");
            return null;
        }
        // 手配メモは連行基準 WantedPerson が有効な日でないと判定に効かない（プレイヤーには手配が出ているように見えてしまう）
        var ruleManager = ServiceLocator.Instance.ruleManager;
        if (memoData.effectType == MemoEffectType.Wanted && ruleManager != null && !ruleManager.IsDetainCriterionActive(DetainCriterion.WantedPerson))
        {
            Debug.LogWarning($"手配メモ（{memoId}）が届きましたが、連行基準 WantedPerson が今日は有効ではありません。RuleConfig の detainCriteria を確認してください。");
        }

        // プレハブを生成
        GameObject memoObj = Instantiate(memoPrefab, documentParent);
        MemoUI memoUI = memoObj.GetComponent<MemoUI>();

        if (memoUI != null)
        {
            // 文字をセットして、管理リスト（片付け用）に追加
            memoUI.SetData(callerName, memoData);
            permanentMemoList.Add(memoUI);
        }

        // 画面下からスライドインさせるアニメーションを開始
        StartCoroutine(AnimateDocumentFromBottom(memoObj.GetComponent<RectTransform>(), GetMiniDeskCenter()));

        return memoUI;
    }
}
