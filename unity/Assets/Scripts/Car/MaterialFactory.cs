using System.Collections.Generic;
using UnityEngine;

namespace RbrSetup.App
{
    /// <summary>
    /// Creates coloured materials by copying the default material Unity gives primitives.
    /// That default uses the active render pipeline's lit shader (URP Lit or built-in Standard),
    /// so this works in either pipeline and the shader is always included in builds.
    /// </summary>
    public static class MaterialFactory
    {
        private static readonly Dictionary<(Color, float), Material> Cache = new Dictionary<(Color, float), Material>();
        private static Material _template;

        /// <param name="color">Base colour.</param>
        /// <param name="smoothness">0 = matte, 1 = mirror.</param>
        public static Material Get(Color color, float smoothness = 0.4f)
        {
            if (Cache.TryGetValue((color, smoothness), out var cached) && cached != null) return cached;

            var material = new Material(Template) { color = color };
            SetSmoothness(material, smoothness);
            Cache[(color, smoothness)] = material;
            return material;
        }

        /// <summary>A fresh, uncached copy of the default material, for callers that change it later.</summary>
        public static Material CreateUnique(Color color, float smoothness = 0.4f)
        {
            var material = new Material(Template) { color = color };
            SetSmoothness(material, smoothness);
            return material;
        }

        public static void SetSmoothness(Material material, float smoothness)
        {
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness); // URP
            if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", smoothness); // built-in
        }

        private static Material Template
        {
            get
            {
                if (_template != null) return _template;
                var probe = GameObject.CreatePrimitive(PrimitiveType.Cube);
                _template = probe.GetComponent<Renderer>().sharedMaterial;
                Object.Destroy(probe);
                return _template;
            }
        }
    }
}
