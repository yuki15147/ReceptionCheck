using UnityEngine;
using UnityEngine.UI.Extensions;

[RequireComponent(typeof(UILineRenderer))]
public class DocumentComparisonLine : MonoBehaviour
{
    private RectTransform rectA;
    private RectTransform rectB;
    private UILineRenderer lineRenderer;

    void Awake()
    {
        lineRenderer = GetComponent<UILineRenderer>();
        
        lineRenderer.color = Color.brown;
    }

    // 外部から、繋ぐ対象を受け取る
    public void Connect(RectTransform a, RectTransform b)
    {
        rectA = a;
        rectB = b;
        UpdateLine(); // 初期描画
    }

    // 毎フレーム座標を更新して、書類の移動についていく
    void Update()
    {
        if (rectA != null && rectB != null)
        {
            UpdateLine();
        }
    }

    void UpdateLine()
    {
        if (lineRenderer == null || rectA == null || rectB == null)
        {
            return;
        }

        // 現在の座標を取得
        Vector3 targetWorldB = rectB.position;
        Vector3 targetWorldA = rectA.position;

        // 文字のフチのワールド座標を計算
        Vector2 pointA = GetEdgePoint(rectA, targetWorldB);
        Vector2 pointB = GetEdgePoint(rectB, targetWorldA);

        // 線のローカル座標系に変換
        Vector2 localA = transform.InverseTransformPoint(pointA);
        Vector2 localB = transform.InverseTransformPoint(pointB);
        
        // 線の出どころを、上下左右の面のど真ん中にスナップさせる
        float dx = localB.x - localA.x;
        float dy = localB.y - localA.y;
        
        Vector2[] points;
        // 位置関係によって中間で曲げる
        if (Mathf.Abs(dx) > Mathf.Abs(dy))
        {
            // 横に遠い場合：「横 → 縦 → 横」のZ字型（2回曲がる）
            // ※縦の位置がピッタリ同じなら一直線
            Vector2 corner1 = new Vector2(localA.x + dx / 2f, localA.y);
            Vector2 corner2 = new Vector2(localA.x + dx / 2f, localB.y);
            points = new Vector2[] { localA, corner1, corner2, localB };
        }
        else
        {
            // 縦に遠い場合：「縦 → 横 → 縦」のZ字型（2回曲がる）
            // ※縦の位置がピッタリ同じなら一直線
            Vector2 corner1 = new Vector2(localA.x, localA.y + dy / 2f);
            Vector2 corner2 = new Vector2(localB.x, localA.y + dy / 2f);
            points = new Vector2[] { localA, corner1, corner2, localB };
        }

        // UILineRendererの点を更新
        lineRenderer.Points = points;
        
        // 描画を強制更新
        lineRenderer.SetAllDirty();
    }

    // --- 以前作成した、四角形のフチを計算するロジック（TransformPoint/InverseTransformPointを使うためスケール対応済み） ---
    private Vector2 GetEdgePoint(RectTransform rect, Vector3 targetWorldPos)
    {
        // ターゲットの世界座標を、自分のローカル座標に変換（これでスケールが考慮される）
        Vector3 localTarget = rect.InverseTransformPoint(targetWorldPos);
        Vector3 localCenter = Vector3.zero;
        Vector3 localDir = (localTarget - localCenter).normalized;

        float halfWidth = rect.rect.width / 2f;
        float halfHeight = rect.rect.height / 2f;

        float distToXEdge = (localDir.x == 0) ? float.MaxValue : Mathf.Abs(halfWidth / localDir.x);
        float distToYEdge = (localDir.y == 0) ? float.MaxValue : Mathf.Abs(halfHeight / localDir.y);

        float dist = Mathf.Min(distToXEdge, distToYEdge);
        Vector3 localEdge = localCenter + localDir * dist;

        // ローカルでのエッジ位置を、世界座標に変換して返す
        return rect.TransformPoint(localEdge);
    }
}
