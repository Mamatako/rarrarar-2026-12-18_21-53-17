using UnityEngine;

namespace ARFurniture
{
    /// <summary>
    /// Кроссплатформенный помощник создания материалов (совместим с URP и Built-in Render Pipeline).
    /// Предотвращает появление «розовых» материалов при сборке проекта на разных рендер-пайплайнах.
    /// </summary>
    public static class MaterialHelper
    {
        public static Shader FindLitShader()
        {
            Shader s = Shader.Find("Universal Render Pipeline/Lit");
            if (s != null) return s;
            s = Shader.Find("Standard");
            if (s != null) return s;
            return Shader.Find("Sprites/Default");
        }

        public static Shader FindUnlitShader()
        {
            Shader s = Shader.Find("Universal Render Pipeline/Unlit");
            if (s != null) return s;
            s = Shader.Find("Unlit/Transparent");
            if (s != null) return s;
            return Shader.Find("Sprites/Default");
        }

        public static Material CreateLitMaterial(Color color, float smoothness = 0.25f, float metallic = 0f, bool emission = false, Color emissionColor = default)
        {
            Material mat = new Material(FindLitShader());
            SetColor(mat, color);

            if (mat.HasProperty("_Smoothness"))
                mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Glossiness"))
                mat.SetFloat("_Glossiness", smoothness);
            if (mat.HasProperty("_Metallic"))
                mat.SetFloat("_Metallic", metallic);

            if (emission)
            {
                mat.EnableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionColor"))
                    mat.SetColor("_EmissionColor", emissionColor);
            }

            return mat;
        }

        public static Material CreateTransparentMaterial(Color color, Texture2D mainTex = null, Vector2? tiling = null)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Unlit");
            Material mat;

            if (s != null)
            {
                mat = new Material(s);
                mat.SetFloat("_Surface", 1f); // Transparent
                mat.SetFloat("_Blend", 0f);   // Alpha
                mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0);
                mat.DisableKeyword("_ALPHATEST_ON");
                mat.EnableKeyword("_ALPHABLEND_ON");
                mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            else
            {
                s = Shader.Find("Standard");
                mat = new Material(s != null ? s : Shader.Find("Sprites/Default"));
                if (mat.HasProperty("_Mode"))
                {
                    mat.SetFloat("_Mode", 3f); // Transparent
                    mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    mat.SetInt("_ZWrite", 0);
                    mat.DisableKeyword("_ALPHATEST_ON");
                    mat.EnableKeyword("_ALPHABLEND_ON");
                    mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                    mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                }
            }

            SetColor(mat, color);
            if (mainTex != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", mainTex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", mainTex);
                if (tiling.HasValue)
                {
                    if (mat.HasProperty("_BaseMap")) mat.SetTextureScale("_BaseMap", tiling.Value);
                    if (mat.HasProperty("_MainTex")) mat.SetTextureScale("_MainTex", tiling.Value);
                }
            }

            return mat;
        }

        public static void SetColor(Material mat, Color color)
        {
            if (mat == null) return;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
        }
    }
}
