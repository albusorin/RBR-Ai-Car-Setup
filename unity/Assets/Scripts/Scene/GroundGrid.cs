using UnityEngine;

namespace RbrSetup.App
{
    /// <summary>
    /// Gives a Plane a generated grid texture (one cell per metre by default), so ride height and
    /// track width have a visual reference. Works with any render pipeline.
    /// </summary>
    [RequireComponent(typeof(MeshRenderer))]
    public sealed class GroundGrid : MonoBehaviour
    {
        [SerializeField] private Color background = new Color(0.17f, 0.18f, 0.21f);
        [SerializeField] private Color line = new Color(0.30f, 0.32f, 0.37f);
        [Tooltip("Grid cell size in metres.")]
        [SerializeField] private float cellSize = 1f;
        [SerializeField] private int textureSize = 128;
        [SerializeField] private int lineWidthPixels = 2;

        private void Awake()
        {
            var meshRenderer = GetComponent<MeshRenderer>();
            var material = MaterialFactory.CreateUnique(Color.white, 0.05f);
            material.mainTexture = CreateTexture();

            // Unity's Plane is 10 x 10 units before scaling.
            Vector3 size = transform.lossyScale * 10f;
            material.mainTextureScale = new Vector2(size.x / cellSize, size.z / cellSize);
            meshRenderer.sharedMaterial = material;
        }

        private Texture2D CreateTexture()
        {
            var texture = new Texture2D(textureSize, textureSize, TextureFormat.RGBA32, true)
            {
                name = "GroundGrid",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8
            };

            var pixels = new Color[textureSize * textureSize];
            for (int y = 0; y < textureSize; y++)
            {
                for (int x = 0; x < textureSize; x++)
                {
                    // Lines along the left and bottom edges; tiling turns them into a grid.
                    bool onLine = x < lineWidthPixels || y < lineWidthPixels;
                    pixels[y * textureSize + x] = onLine ? line : background;
                }
            }

            texture.SetPixels(pixels);
            texture.Apply(true, true);
            return texture;
        }
    }
}
