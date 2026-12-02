using UnityEngine;
using UnityEngine.UI;

// 깨진 유리 조각 하나. 화면을 찍은 텍스처의 일부를 다각형으로 잘라 그린다.
public class OnaipShard : MaskableGraphic
{
    public Texture tex;
    public Vector2[] pts;   // 조각 중심 기준 꼭짓점
    public Vector2[] uvs;
    public Vector2 velocity;
    public float spin, zoom;

    public override Texture mainTexture => tex != null ? tex : s_WhiteTexture;

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (pts == null || pts.Length < 3) return;
        for (int i = 0; i < pts.Length; i++) vh.AddVert(pts[i], color, uvs[i]);
        for (int i = 1; i < pts.Length - 1; i++) vh.AddTriangle(0, i, i + 1);
    }
}
