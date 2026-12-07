using UnityEngine;
using UnityEngine.EventSystems;
using System.Collections.Generic;
using System.Collections;

public class DragDoc : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerDownHandler
{
    private RectTransform rectTransform;
    private CanvasGroup canvasGroup;
    private DocumentItemBase docBase;

    // 補間の滑らかさ（数値が小さいほどゆっくり、大きいほど素早い）
    [SerializeField] private float smoothSpeed = 15f;
     
    [Header("エリアによるサイズ変更")]
    [Tooltip("画面左端から何％の位置を境界にするか（0.0～1.0）。例：0.3 なら左から30%")]
    [Range(0f, 1f)]
    public float borderRatio = 0.3f;
    [Tooltip("右側（作業エリア）にいる時のサイズ")]
    public float normalScale = 1f;
    [Tooltip("左側（全貌エリア）にいる時のアイコンサイズ")]
    public float iconScale = 0.35f;
    [Tooltip("サイズが切り替わるスピード")]
    public float scaleSpeed = 8f;

    // スナップバック（定位置に戻る）用の設定
    public bool useSnapBack = false;                 // 定位置に戻る機能をONにするか
    [HideInInspector] public Vector2 snapBackPosition;                 // 戻るべき定位置の座標
    private List<RectTransform> validDropZones = new List<RectTransform>(); // 離してもOKな範囲（デスクなど）
    [Tooltip("定位置に戻るスピード（秒数）")]
    public float snapBackDuration = 0.5f;
    private Coroutine snapBackCoroutine;
     
    private Vector2 targetPosition;
    private bool isDragging = false;
     
    void Awake()
    {
        // 自分の位置情報（RectTransform）を取得
        rectTransform = GetComponent<RectTransform>();
        // 重なり順や透明度を制御するためにCanvasGroupを追加（後で使います）
        canvasGroup = gameObject.AddComponent<CanvasGroup>();
         
        // 最初は現在の位置を目標地点にする
        targetPosition = transform.localPosition;
         
        // 自分と同じオブジェクトについている DocumentItemBaseを取得
        docBase = GetComponent<DocumentItemBase>();
         
        if (useSnapBack)
        {
            // 定位置を取っておく
            snapBackPosition = GetComponent<RectTransform>().anchoredPosition;
            if (ServiceLocator.Instance.gameManager != null)
            {
                validDropZones = ServiceLocator.Instance.gameManager.deskAreas;
            }
        }
    }

    void Update()
    {
        // ドラッグ中、現在の位置から目標地点へ向かって滑らかに移動させる
        if (isDragging)
        {
            Vector2 nextPos = Vector2.Lerp(
                transform.localPosition, 
                targetPosition, 
                Time.deltaTime * smoothSpeed
            );
            // 計算後の位置をクランプ（制限）して適用
            transform.localPosition = GetClampedPosition(nextPos);
        }
         
        // 画面サイズ対応の境界線計算
        float actualBorderX = 0f;
        RectTransform parentRect = transform.parent.GetComponent<RectTransform>();
        if (parentRect != null)
        {
            // 親の実際の横幅をもとに、境界線のローカルX座標を割り出す
            actualBorderX = parentRect.rect.width * (borderRatio - parentRect.pivot.x);
        }
         
        // 現在地が境界線より左ならアイコン化、右なら通常サイズ
        float targetScaleValue = (transform.localPosition.x < actualBorderX) ? iconScale : normalScale;
        Vector3 targetScale = new Vector3(targetScaleValue, targetScaleValue, 1f);
         
        transform.localScale = Vector3.Lerp(transform.localScale, targetScale, Time.deltaTime * scaleSpeed);
    }
    
    // クリック（タップ）された瞬間に呼ばれる
    public void OnPointerDown(PointerEventData eventData)
    {
        if (docBase != null && !docBase.IsDraggable)
        {
            return;
        }
        
        //戻っている途中にクリック（掴む）されたら、自動移動をストップする
        if (snapBackCoroutine != null)
        {
            StopCoroutine(snapBackCoroutine);
            snapBackCoroutine = null;
        }
        
        // 重なり順を一番手前にする
        transform.SetAsLastSibling();
    }
     
    // ドラッグを始めたとき
    public void OnBeginDrag(PointerEventData eventData)
    {
        // 照合モード中はドラッグしない
        if (ServiceLocator.Instance.inspectManager != null && ServiceLocator.Instance.inspectManager.isInspectMode)
        {
            eventData.pointerDrag = null; // 「何もドラッグしていません」と上書きする
            return;
        }
         
        if (docBase != null && !docBase.IsDraggable)
        {
            return;
        }  
         
        isDragging = true;
        // ドラッグ中、少し透けさせる
        canvasGroup.alpha = 0.7f;
         
        // ドラッグ中は当たり判定を消し、下のUI（返却エリア）に判定を貫通させる
        canvasGroup.blocksRaycasts = false;
         
        // 掴んだ瞬間の位置を初期目標にする
        targetPosition = transform.localPosition;
    }

    // ドラッグ中（マウスを動かしている間ずっと呼ばれる）
    public void OnDrag(PointerEventData eventData)
    {        
        if (docBase != null && !docBase.IsDraggable)
        {
            return;
        }
         
        // Canvasのスケールを取得して、移動量を補正する
        // 親（Canvas）のスケールで割ることで、マウスの動きとUIの動きを一致させます
        Vector2 delta = eventData.delta / GetComponentInParent<Canvas>().scaleFactor;
        // マウスの移動量を目標地点に加算していく
        targetPosition += delta;
    }

    // ドラッグを終えたとき
    public void OnEndDrag(PointerEventData eventData)
    {
        if (docBase != null && !docBase.IsDraggable)
        {
            return;
        }
         
        isDragging = false;
        // 透明度を元に戻す
        canvasGroup.alpha = 1.0f;
         
        //ドラッグが終わったら当たり判定を元に戻す
        canvasGroup.blocksRaycasts = true;
         
        if (useSnapBack)
        {
            bool isInsideValidZone = false;

            // 許可されたエリア（デスクやミニデスク）の上にマウスがあるか判定
            foreach (var zone in validDropZones)
            {
                if (zone != null && RectTransformUtility.RectangleContainsScreenPoint(zone, eventData.position, eventData.pressEventCamera))
                {
                    isInsideValidZone = true;
                    break;
                }
            }

            if (!isInsideValidZone)
            {
                // 瞬間移動ではなく、ゆっくり定位置へ戻す
                if (snapBackCoroutine != null)
                {
                    StopCoroutine(snapBackCoroutine);
                }
                snapBackCoroutine = StartCoroutine(SnapBackRoutine());
            }
        }
    }
     
    // 位置(pos)を渡すと、画面内に収めた新しい位置を返すメソッド
    Vector2 GetClampedPosition(Vector2 pos)
    {
        // 自分の親のRectTransformを取得する
        RectTransform parentRect = transform.parent.GetComponent<RectTransform>();
        if (parentRect == null)
        {
            return pos;
        }

        // 親座標情報と、自分のサイズ・中心点を取得
        Rect pRect = parentRect.rect;
        Rect myRect = rectTransform.rect;
        Vector2 pivot = rectTransform.pivot;
         
        // 現在のスケールを掛け合わせて実際の「見た目のサイズ」を計算
        float currentWidth = myRect.width * transform.localScale.x;
        float currentHeight = myRect.height * transform.localScale.y;

        // 動ける限界値の計算
        // 親の枠の端（xMin, xMax 等）から、自分のサイズ分だけ内側に狭める
        float minX = pRect.xMin + (currentWidth * pivot.x);
        float maxX = pRect.xMax - (currentWidth * (1f - pivot.x));
        float minY = pRect.yMin + (currentHeight * pivot.y);
        float maxY = pRect.yMax - (currentHeight * (1f - pivot.y));

        // 渡された位置を制限範囲に閉じ込める
        float clampedX = Mathf.Clamp(pos.x, minX, maxX);
        float clampedY = Mathf.Clamp(pos.y, minY, maxY);

        return new Vector2(clampedX, clampedY);
    }

    // 滑らかに定位置へ戻るアニメーション処理
    private IEnumerator SnapBackRoutine()
    {
        RectTransform rect = GetComponent<RectTransform>();
        Vector2 startPos = rect.anchoredPosition;
        float elapsedTime = 0f;

        while (elapsedTime < snapBackDuration)
        {
            elapsedTime += Time.deltaTime;
            
            // 進行割合（0.0 ～ 1.0）
            float t = elapsedTime / snapBackDuration;
            
            // イージング計算：最初スッと動いて、最後はふんわり止まる（Ease Out）
            t = t * (2f - t); 
            
            // 現在地から目標地点まで、割合(t)に応じて少しずつ座標を更新する
            rect.anchoredPosition = Vector2.Lerp(startPos, snapBackPosition, t);
            
            // 1フレーム待つ
            yield return null;
        }

        // 最後にピッタリ目標座標を合わせて完了
        rect.anchoredPosition = snapBackPosition;
        snapBackCoroutine = null;
    }
}