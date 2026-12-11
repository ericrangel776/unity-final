using UnityEngine;
using UnityEngine.UI;

namespace DeckArpg.UI
{
    /// <summary>
    /// Moves a graphic's drawn mesh by <see cref="Offset"/> (in the graphic's local units) without touching its
    /// RectTransform, so layout code and tests always read the final layout (docs/specs/m5.9-step7-ship.md, Motion).
    /// Added and driven by <see cref="UiMotionOffset"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UiMotionMesh : BaseMeshEffect
    {
        private static readonly System.Collections.Generic.List<UIVertex> Verts = new System.Collections.Generic.List<UIVertex>();
        private Vector2 offset;

        public Vector2 Offset
        {
            get => offset;
            set
            {
                if (offset == value) return;
                offset = value;
                if (graphic != null) graphic.SetVerticesDirty();
            }
        }

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || offset == Vector2.zero) return;
            Verts.Clear();
            vh.GetUIVertexStream(Verts);
            var shift = new Vector3(offset.x, offset.y, 0f);
            for (int i = 0; i < Verts.Count; i++)
            {
                var v = Verts[i];
                v.position += shift;
                Verts[i] = v;
            }
            vh.Clear();
            vh.AddUIVertexTriangleStream(Verts);
        }
    }
}
