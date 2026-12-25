using UnityEngine;

namespace RbrSetup.App
{
    /// <summary>
    /// A coil spring mesh: a round tube following a helix between two points. The mesh is rebuilt
    /// when the length or wire thickness changes, so the wire stays round as the spring compresses
    /// (scaling a fixed mesh would flatten it).
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class CoilSpring : MonoBehaviour
    {
        [SerializeField] private float coilRadius = 0.055f;
        [SerializeField] private float turns = 7f;
        [SerializeField] private int segmentsPerTurn = 18;
        [SerializeField] private int tubeSides = 8;

        private Mesh _mesh;
        private float _length = 0.3f;
        private float _wireRadius = 0.008f;
        private float _builtLength = -1f;
        private float _builtWireRadius = -1f;

        public MeshRenderer MeshRenderer { get; private set; }

        /// <summary>Wire radius in metres.</summary>
        public float WireRadius
        {
            get => _wireRadius;
            set
            {
                _wireRadius = Mathf.Clamp(value, 0.001f, coilRadius * 0.5f);
                RebuildIfNeeded();
            }
        }

        private void Awake()
        {
            _mesh = new Mesh { name = "CoilSpring" };
            _mesh.MarkDynamic();
            GetComponent<MeshFilter>().sharedMesh = _mesh;
            MeshRenderer = GetComponent<MeshRenderer>();
            RebuildIfNeeded();
        }

        private void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
        }

        /// <summary>Places the spring between two world points (bottom seat to top seat).</summary>
        public void SetEnds(Vector3 bottom, Vector3 top)
        {
            Vector3 direction = top - bottom;
            float length = direction.magnitude;
            if (length < 1e-4f) return;

            transform.SetPositionAndRotation(bottom, Quaternion.FromToRotation(Vector3.up, direction / length));
            transform.localScale = Vector3.one;
            _length = length;
            RebuildIfNeeded();
        }

        private void RebuildIfNeeded()
        {
            if (_mesh == null) return;
            if (Mathf.Abs(_length - _builtLength) < 0.0005f && Mathf.Abs(_wireRadius - _builtWireRadius) < 0.0001f) return;

            Build();
            _builtLength = _length;
            _builtWireRadius = _wireRadius;
        }

        private void Build()
        {
            int rings = Mathf.Max(2, Mathf.CeilToInt(turns * segmentsPerTurn) + 1);
            int sides = Mathf.Max(3, tubeSides);

            var vertices = new Vector3[rings * sides];
            var normals = new Vector3[rings * sides];
            var triangles = new int[(rings - 1) * sides * 6];

            // Keep the wire inside the two end points.
            float height = Mathf.Max(0.001f, _length - 2f * _wireRadius);
            float totalAngle = turns * 2f * Mathf.PI;

            for (int i = 0; i < rings; i++)
            {
                float t = i / (float)(rings - 1);
                float angle = t * totalAngle;
                float cos = Mathf.Cos(angle), sin = Mathf.Sin(angle);

                var centre = new Vector3(coilRadius * cos, _wireRadius + t * height, coilRadius * sin);
                var tangent = new Vector3(-coilRadius * sin * totalAngle, height, coilRadius * cos * totalAngle).normalized;
                var radial = new Vector3(cos, 0f, sin);           // perpendicular to the tangent
                var binormal = Vector3.Cross(tangent, radial);

                for (int j = 0; j < sides; j++)
                {
                    float theta = j / (float)sides * 2f * Mathf.PI;
                    Vector3 offset = radial * Mathf.Cos(theta) + binormal * Mathf.Sin(theta);
                    vertices[i * sides + j] = centre + offset * _wireRadius;
                    normals[i * sides + j] = offset;
                }
            }

            // With binormal = tangent × radial, (a, b, c) winds so Unity sees the outside as the front face.
            int k = 0;
            for (int i = 0; i < rings - 1; i++)
            {
                for (int j = 0; j < sides; j++)
                {
                    int a = i * sides + j;
                    int b = i * sides + (j + 1) % sides;
                    int c = a + sides;
                    int d = b + sides;
                    triangles[k++] = a; triangles[k++] = b; triangles[k++] = c;
                    triangles[k++] = b; triangles[k++] = d; triangles[k++] = c;
                }
            }

            _mesh.Clear();
            _mesh.vertices = vertices;
            _mesh.normals = normals;
            _mesh.triangles = triangles;
            _mesh.RecalculateBounds();
        }
    }
}
