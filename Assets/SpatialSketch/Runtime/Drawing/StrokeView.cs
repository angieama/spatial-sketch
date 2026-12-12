using SpatialSketch.Core;
using UnityEngine;

namespace SpatialSketch.Drawing
{
    /// <summary>Renders one stroke as a tube mesh. Rebuilds at most once per frame while the stroke grows.</summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class StrokeView : MonoBehaviour
    {
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        public Stroke Stroke { get; private set; }

        readonly MeshData _data = new MeshData();
        Mesh _mesh;
        MaterialPropertyBlock _block;
        bool _dirty;

        public static StrokeView Create(Stroke stroke, Transform parent, Material material)
        {
            var go = new GameObject($"Stroke {stroke.id}", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            var view = go.AddComponent<StrokeView>();
            view.Init(stroke, material);
            return view;
        }

        void Init(Stroke stroke, Material material)
        {
            Stroke = stroke;
            _mesh = new Mesh { name = "Stroke" };
            _mesh.MarkDynamic();
            GetComponent<MeshFilter>().sharedMesh = _mesh;
            var r = GetComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _block = new MaterialPropertyBlock();
            _block.SetColor(BaseColorId, stroke.color);
            r.SetPropertyBlock(_block);
            Rebuild();
        }

        public void MarkDirty() => _dirty = true;

        void LateUpdate()
        {
            if (!_dirty) return;
            _dirty = false;
            Rebuild();
        }

        public void Rebuild()
        {
            TubeMeshBuilder.Build(Stroke.points, Stroke.radius, Stroke.radius > 0.006f ? 12 : 8, into: _data);
            _data.ApplyTo(_mesh);
        }

        void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
        }
    }
}
