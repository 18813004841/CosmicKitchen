using UnityEngine;
using UnityEngine.UI;

namespace CosmicKitchen
{
    // Keep the circular face crop inside the badge without a stencil or another canvas.
    public sealed class DayPortrait : RawImage
    {
        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            const int sides = 40;
            Rect rect = rectTransform.rect;
            Rect uv = uvRect;
            vertices.Clear();
            vertices.AddVert(rect.center, color, uv.center);
            for (int i = 0; i < sides; i++)
            {
                float angle = -2 * Mathf.PI * i / sides;
                var radial = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * .5f;
                vertices.AddVert(rect.center + Vector2.Scale(radial, rect.size), color,
                    uv.center + Vector2.Scale(radial, uv.size));
                vertices.AddTriangle(0, i + 1, 1 + (i + 1) % sides);
            }
        }
    }
}
