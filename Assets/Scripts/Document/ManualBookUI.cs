using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;
using System;

public class ManualBookUI : DocumentItemBase
{
    [Header("ページ管理 (見開き)")] [Tooltip("常に表示するページ (0:左, 1:右) の順で登録")]
    public GameObject[] basePages;

    public Button nextButton;
    public Button prevButton;

    private int currentLeftPageIndex = 0;

    // その日に実際にめくることができるページのリスト
    private List<GameObject> activePages = new List<GameObject>();

    // 動的に生成されたページを追跡・破棄するためのリスト
    private List<GameObject> generatedPages = new List<GameObject>();

    [Header("動的コンテンツ用コンテナ (基本ルール)")] [Header("UIパーツ")]
    public Transform rulePageContainer;

    public GameObject rowPrefab;

    [Tooltip("1ページにルールを並べられる高さ。入りきらない時は rulePageContainer のあるページを複製してページを増やす")]
    public float ruleAreaHeight = 108f;

    [Tooltip("ルールの文字の大きさ。文が長い時は文字を縮めず、行を高くする")]
    public float ruleFontSize = 10f;

    [Tooltip("ルール1行の最小の高さ（短い文でもこの高さは取る）")]
    public float ruleRowHeight = 40f;

    [Header("動的ページ生成 (VIP)")] [Tooltip("VIPページ1枚分のプレハブ（中にVipContainerを持つ）")]
    public GameObject vipPagePrefab;

    [Tooltip("1ページに配置できる最大のVIP人数")] public int maxVipsPerPage = 4;

    [Tooltip("VIP1人分のプレハブ（ImageとTextMeshProUGUIを含む）")]
    public GameObject vipEntryPrefab;

    [Tooltip("生成したページを配置する親オブジェクト（本全体のパネルなど）")]
    public Transform pagesParent;

    // 客には返却しない書類
    public override bool IsReturnable => false;

    void Start()
    {
        // ページめくりボタンのイベント登録
        if (nextButton != null)
        {
            nextButton.onClick.AddListener(NextPage);
        }

        if (prevButton != null)
        {
            prevButton.onClick.AddListener(PrevPage);
        }
    }

    // ゲーム開始時（または日の開始時）に呼ばれる
    public void SetupManual(List<RuleType> activeRules)
    {
        // ==========================================
        // 1. 前日の動的ページを破棄
        // ==========================================
        foreach (var page in generatedPages)
        {
            if (page != null) Destroy(page.gameObject);
        }

        generatedPages.Clear();
        activePages.Clear();

        // ==========================================
        // 2. ルールの行を作り、ページに詰めていく
        //    文字の大きさは変えず、行の高さを文の長さに合わせる。ページに入りきらなくなったら、
        //    1ページ目を複製して次のページを作る
        // ==========================================
        GameObject firstRulePage = FindPageContaining(rulePageContainer);
        List<GameObject> extraRulePages = new List<GameObject>();

        ClearChildren(rulePageContainer);

        // 連行基準（警備員を呼ぶ基準）はルールの後ろに同じ行の形で並べる
        List<DetainCriterion> detainCriteria = (ServiceLocator.Instance != null && ServiceLocator.Instance.ruleManager != null)
            ? ServiceLocator.Instance.ruleManager.GetActiveDetainCriteria()
            : new List<DetainCriterion>();
        int rowCount = activeRules.Count + detainCriteria.Count;

        Transform ruleContainer = rulePageContainer;
        float usedHeight = 0f;  // 今のページに並べた行の高さの合計
        bool hasWarnedNoExtraPage = false;

        for (int i = 0; i < rowCount; i++)
        {
            GameObject rowObj = Instantiate(rowPrefab, ruleContainer);
            RectTransform rowRect = rowObj.GetComponent<RectTransform>();
            TextMeshProUGUI ruleText = rowObj.GetComponentInChildren<TextMeshProUGUI>();
            InspectableItem inspectItem = rowObj.GetComponentInChildren<InspectableItem>();

            if (i < activeRules.Count)
            {
                RuleType rule = activeRules[i];
                if (ruleText != null)
                {
                    ruleText.text = GetRuleDescription(rule);
                }
                if (inspectItem != null)
                {
                    inspectItem.category = InspectCategory.Rule;
                    inspectItem.value = rule.ToString();
                }
            }
            else
            {
                DetainCriterion criterion = detainCriteria[i - activeRules.Count];
                if (ruleText != null)
                {
                    ruleText.text = GetDetainCriterionDescription(criterion);
                }
                // 連行基準は照合の相手にしない（当てはまるかは、名簿の顔やメモとの照合で見抜く）
                // ※無効にしたコンポーネントにはクリックが届かない
                if (inspectItem != null)
                {
                    inspectItem.enabled = false;
                }
            }

            float rowHeight = FitRuleRowHeight(rowRect, ruleText);

            // 今のページに入りきらなければ、次のページへ移す（1行目はどれだけ長くてもそのページに置く）
            if (usedHeight > 0f && usedHeight + rowHeight > ruleAreaHeight)
            {
                if (firstRulePage == null)
                {
                    if (!hasWarnedNoExtraPage)
                    {
                        Debug.LogWarning("rulePageContainer が basePages のどのページにも入っていないため、ルールのページを増やせません。");
                        hasWarnedNoExtraPage = true;
                    }
                }
                else
                {
                    GameObject page = Instantiate(firstRulePage, firstRulePage.transform.parent);
                    generatedPages.Add(page);
                    extraRulePages.Add(page);

                    // 複製元のルール行も一緒に複製されているので消しておく
                    ruleContainer = page.transform.Find(GetRelativePath(firstRulePage.transform, rulePageContainer));
                    ClearChildren(ruleContainer);
                    rowObj.transform.SetParent(ruleContainer, false);
                    usedHeight = 0f;
                }
            }

            if (rowHeight > ruleAreaHeight)
            {
                Debug.LogWarning($"マニュアルの1行が1ページに入りきりません（高さ {rowHeight:0} / {ruleAreaHeight:0}）：{(ruleText != null ? ruleText.text : "")}");
            }
            usedHeight += rowHeight;
        }

        // ==========================================
        // 3. 本日の有効ページを構築する
        // ==========================================
        if (basePages != null)
        {
            foreach (var basePage in basePages)
            {
                if (basePage == null)
                {
                    continue;
                }

                // ルールが2ページ以上ある時は、空白ページの代わりにルールの続きを置く
                if (extraRulePages.Count > 0 && basePage != firstRulePage && basePage.transform.childCount == 0)
                {
                    continue;
                }

                activePages.Add(basePage);

                // ルールの続きは1ページ目のすぐ後ろ（見開きの右側）から並べる
                if (basePage == firstRulePage)
                {
                    activePages.AddRange(extraRulePages);
                }
            }
        }

        // 並び順どおりに、偶数番目を左・奇数番目を右に置き直す（ルールの1ページ目が左に来る）
        for (int i = 0; i < activePages.Count; i++)
        {
            PlacePageOnSide(activePages[i], i % 2 == 0);
        }

        // VIPルールの判定
        bool isVipRuleActive = activeRules.Contains(RuleType.VIPReception);

        // ==========================================
        // 5. VIPリストの動的生成
        // ==========================================
        if (isVipRuleActive && ServiceLocator.Instance != null && vipPagePrefab != null && vipEntryPrefab != null)
        {
            var allVisitors = ServiceLocator.Instance.masterDataManager.visitorMaster.visitors;

            List<VisitorInfo> vipList = new List<VisitorInfo>();
            foreach (var visitor in allVisitors)
            {
                // なりすまし（isImpostor）は本人と同じ名前で登録しているので、名簿には本人だけを載せる
                if (!string.IsNullOrEmpty(visitor.name) && visitor.isVIP && !visitor.isImpostor)
                {
                    vipList.Add(visitor);
                }
            }

            int pageCount = Mathf.CeilToInt((float)vipList.Count / maxVipsPerPage);
            Transform parent = pagesParent != null ? pagesParent : this.transform;

            for (int i = 0; i < pageCount; i++)
            {
                // 現在追加しようとしているページが「左(偶数)」か「右(奇数)」かを判定
                bool isLeftPage = (activePages.Count % 2 == 0);

                GameObject newPage = Instantiate(vipPagePrefab, parent);
                generatedPages.Add(newPage);
                activePages.Add(newPage);

                //自動レイアウト調整：背景画像（note_06.png）の左半分か右半分に自動でフィットさせる
                RectTransform rect = newPage.GetComponent<RectTransform>();
                if (rect != null)
                {
                    if (isLeftPage)
                    {
                        rect.anchorMin = new Vector2(0f, 0f);
                        rect.anchorMax = new Vector2(0.5f, 1f); // 左半分
                    }
                    else
                    {
                        rect.anchorMin = new Vector2(0.5f, 0f);
                        rect.anchorMax = new Vector2(1f, 1f); // 右半分
                    }

                    // 画像のリング部分や端に被らないように、少し内側に余白(Padding)を設ける
                    rect.offsetMin = new Vector2(10f, 10f); // 左下の余白
                    rect.offsetMax = new Vector2(-10f, -10f); // 右上の余白
                    rect.localScale = Vector3.one;
                }

                Transform container = newPage.transform.Find("VipContainer");
                if (container == null)
                {
                    container = newPage.transform;
                }

                int startIndex = i * maxVipsPerPage;
                int endIndex = Mathf.Min(startIndex + maxVipsPerPage, vipList.Count);

                for (int j = startIndex; j < endIndex; j++)
                {
                    var visitor = vipList[j];
                    GameObject vipObj = Instantiate(vipEntryPrefab, container);

                    Image photo = vipObj.GetComponentInChildren<Image>();
                    if (photo != null && visitor.standingArt != null)
                    {
                        photo.sprite = visitor.standingArt;
                    }

                    TextMeshProUGUI nameText = vipObj.GetComponentInChildren<TextMeshProUGUI>();
                    if (nameText != null)
                    {
                        nameText.text = visitor.name;
                    }
                }
            }

            // 全ページ数が奇数になった場合、右側のページが空白になるように空のページを追加しておく
            if (activePages.Count % 2 != 0)
            {
                GameObject emptyPage = Instantiate(vipPagePrefab, parent);

                // 空白ページなので、中身（VipContainerなど）を削除
                foreach (Transform child in emptyPage.transform) Destroy(child.gameObject);

                generatedPages.Add(emptyPage);
                activePages.Add(emptyPage);

                RectTransform rect = emptyPage.GetComponent<RectTransform>();
                if (rect != null)
                {
                    rect.anchorMin = new Vector2(0.5f, 0f);
                    rect.anchorMax = new Vector2(1f, 1f); // 必ず右半分になる
                    rect.offsetMin = new Vector2(10f, 10f);
                    rect.offsetMax = new Vector2(-10f, -10f);
                    rect.localScale = Vector3.one;
                }
            }
        }

        // もし全ページ数が奇数になった場合、右側のページが空白になるように空のページを追加しておく
        if (activePages.Count % 2 != 0)
        {
            GameObject emptyPage = new GameObject("EmptyPage");
            emptyPage.transform.SetParent(pagesParent != null ? pagesParent : this.transform, false);
            generatedPages.Add(emptyPage);
            activePages.Add(emptyPage);
        }


        // マニュアルが更新されたら最初のページを開き直す
        currentLeftPageIndex = 0;
        UpdatePageVisibility();
    }
    
    // ルールの行の文字を決まった大きさにして、文が収まる高さに行を伸ばす。決めた高さを返す
    // ※行の幅はページの幅から決まる（横は親いっぱいに広がる）ので、レイアウトの計算を待たずに測れる
    private float FitRuleRowHeight(RectTransform rowRect, TextMeshProUGUI ruleText)
    {
        if (rowRect == null)
        {
            return ruleRowHeight;
        }
        if (ruleText == null)
        {
            rowRect.sizeDelta = new Vector2(rowRect.sizeDelta.x, ruleRowHeight);
            return ruleRowHeight;
        }

        ruleText.enableAutoSizing = false;
        ruleText.fontSize = ruleFontSize;

        // 行と文字の枠の高さの差（行の中の上下の余白）は、文の長さに関係なく同じだけ取る
        float padding = rowRect.rect.height - ruleText.rectTransform.rect.height;
        float textHeight = ruleText.GetPreferredValues(ruleText.text, ruleText.rectTransform.rect.width, 0f).y;
        float rowHeight = Mathf.Max(ruleRowHeight, Mathf.Ceil(textHeight + padding));

        rowRect.sizeDelta = new Vector2(rowRect.sizeDelta.x, rowHeight);
        return rowHeight;
    }

    // 指定した部品が入っている basePages のページを返す（見つからなければ null）
    private GameObject FindPageContaining(Transform target)
    {
        if (basePages == null || target == null)
        {
            return null;
        }

        foreach (var page in basePages)
        {
            if (page != null && target.IsChildOf(page.transform))
            {
                return page;
            }
        }
        return null;
    }

    // root から target までの相対パスを返す（複製したページの中で同じ部品を探すため）
    private static string GetRelativePath(Transform root, Transform target)
    {
        string path = target.name;
        for (Transform t = target.parent; t != null && t != root; t = t.parent)
        {
            path = t.name + "/" + path;
        }
        return path;
    }

    // ページを見開きの左右どちらかに置く
    // ※basePages のページは本の中央を挟んで左右対称の位置（x = ±半ページ分）に置かれている前提で、x 座標の符号だけ変える
    private static void PlacePageOnSide(GameObject page, bool isLeftPage)
    {
        RectTransform rect = page.GetComponent<RectTransform>();
        if (rect == null)
        {
            return;
        }

        float x = Mathf.Abs(rect.anchoredPosition.x);
        rect.anchoredPosition = new Vector2(isLeftPage ? -x : x, rect.anchoredPosition.y);
    }

    private static void ClearChildren(Transform parent)
    {
        if (parent == null)
        {
            return;
        }

        foreach (Transform child in parent)
        {
            Destroy(child.gameObject);
        }
    }

    // --- ページめくり処理 ---
    public void NextPage()
    {
        // 2ページ（見開き分）進める
        if (currentLeftPageIndex < activePages.Count - 2)
        {
            currentLeftPageIndex += 2;
            UpdatePageVisibility();
        }
    }

    public void PrevPage()
    {
        // 2ページ（見開き分）戻る
        if (currentLeftPageIndex >= 2)
        {
            currentLeftPageIndex -= 2;
            UpdatePageVisibility();
        }
    }

    private void UpdatePageVisibility()
    {
        // 確実に全ページを非表示へリセット
        if (basePages != null)
        {
            foreach (var p in basePages)
            {
                if (p != null)
                {
                    p.SetActive(false);
                }
            }
        }

        foreach (var p in generatedPages)
        {
            if (p != null)
            {
                p.SetActive(false);
            }
        }

        // アクティブな左・右ページだけを表示
        if (currentLeftPageIndex < activePages.Count && activePages[currentLeftPageIndex] != null)
        {
            activePages[currentLeftPageIndex].SetActive(true);
        }
        if (currentLeftPageIndex + 1 < activePages.Count && activePages[currentLeftPageIndex + 1] != null)
        {
            activePages[currentLeftPageIndex + 1].SetActive(true);
        }

        // めくれない方向の矢印は出さない
        SetPageButtonVisible(prevButton, currentLeftPageIndex > 0);
        SetPageButtonVisible(nextButton, currentLeftPageIndex < activePages.Count - 2);
    }

    // ページめくりボタンを、押せる時だけ表示する
    private static void SetPageButtonVisible(Button button, bool canFlip)
    {
        if (button == null)
        {
            return;
        }

        button.interactable = canFlip;
        button.gameObject.SetActive(canFlip);
    }

    // ルールに対応するテキストを返す
    private string GetRuleDescription(RuleType rule)
    {
        switch (rule)
        {
            case RuleType.BusinessCardRequired:
                return "・来訪者は必ず「名刺」を提出すること。";
            case RuleType.Badge:
                return "・目的に応じた「入館証」を渡すこと。青が一般来客。赤が業者。金がVIP。";
            case RuleType.AppointmentRequired:
                return "・アポイント帳に予約がない者は通さないこと。";
            case RuleType.VIPReception:
                return "・Vipは顔と書類が一致しない「なりすまし」は通さないこと。";
            case RuleType.WorkOrderRequired:
                return "・業者は必ず「作業依頼書」を提出すること。作業日が当日でないものは無効。";
            case RuleType.LateArrivalLimit:
                int toleranceMins = (ServiceLocator.Instance.ruleManager != null) ? ServiceLocator.Instance.ruleManager.lateToleranceMins : 0;
                return $"・アポイント時間より{toleranceMins}分を超えて遅れた者は通さないこと。遅れは「受付票」の到着時刻で確かめる。";
            case RuleType.CompanyBan:
                var bannedCompanies = (ServiceLocator.Instance.ruleManager != null) ? ServiceLocator.Instance.ruleManager.BannedCompanies : null;
                string companyList = (bannedCompanies != null && bannedCompanies.Count > 0) ? string.Join("、", bannedCompanies) : "なし";
                return $"・取引停止中の会社の者は通さないこと。（{companyList}）";
            default: return "";
        }
    }

    // 連行基準に対応するテキストを返す
    private static string GetDetainCriterionDescription(DetainCriterion criterion)
    {
        switch (criterion)
        {
            case DetainCriterion.ImpostorVIP:
                return "【警備員を呼ぶ】顔がVIP名簿と違う「VIPのなりすまし」。";
            case DetainCriterion.WantedPerson:
                return "【警備員を呼ぶ】「手配」の連絡メモに名前がある人物。";
            default:
                return "";
        }
    }

    public override string GetInspectValue(InspectCategory category)
    {
        return String.Empty; // マニュアル全体としての照合値は持たない
    }
}
