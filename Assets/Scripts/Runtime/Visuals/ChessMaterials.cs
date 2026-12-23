using UnityEngine;
using UnityEngine.Rendering;
using XRChess.Core;

namespace XRChess.Visuals
{
    public static class ChessMaterials
    {
        // Bright glossy PBR — dark side is oxblood, not black (OST additive display).
        public static readonly Color LightPiece = new Color(0.92f, 0.90f, 0.84f);
        public static readonly Color DarkPiece = new Color(0.45f, 0.10f, 0.14f); // oxblood
        public static readonly Color LightSquare = new Color(0.86f, 0.78f, 0.62f);
        public static readonly Color DarkSquare = new Color(0.18f, 0.28f, 0.42f); // deep blue
        public static readonly Color Highlight = new Color(0.35f, 0.85f, 0.55f, 0.65f);
        public static readonly Color CheckGlow = new Color(1f, 0.35f, 0.15f, 1f);
        public static readonly Color PlacementPad = new Color(0.2f, 0.75f, 1f, 0.45f);

        static Material _lightPiece;
        static Material _darkPiece;
        static Material _lightSquare;
        static Material _darkSquare;
        static Material _highlight;
        static Material _shadowCatcher;
        static Material _pad;

        public static Material LightPieceMat => _lightPiece ??= CreateLit(LightPiece, 0.35f, 0.55f);
        public static Material DarkPieceMat => _darkPiece ??= CreateLit(DarkPiece, 0.4f, 0.5f);
        public static Material LightSquareMat => _lightSquare ??= CreateLit(LightSquare, 0.55f, 0.25f);
        public static Material DarkSquareMat => _darkSquare ??= CreateLit(DarkSquare, 0.5f, 0.3f);
        public static Material HighlightMat => _highlight ??= CreateUnlitTransparent(Highlight);
        public static Material ShadowCatcherMat => _shadowCatcher ??= CreateShadowCatcher();
        public static Material PlacementPadMat => _pad ??= CreateUnlitTransparent(PlacementPad);

        public static Material ForPiece(PieceColor color) =>
            color == PieceColor.White ? LightPieceMat : DarkPieceMat;

        static Material CreateLit(Color color, float smoothness, float metallic)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            var mat = new Material(shader) { name = $"XRChess_{color}" };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
            mat.enableInstancing = true;
            return mat;
        }

        static Material CreateUnlitTransparent(Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Unlit/Color");
            var mat = new Material(shader) { name = "XRChess_Highlight" };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            mat.renderQueue = (int)RenderQueue.Transparent;
            return mat;
        }

        static Material CreateShadowCatcher()
        {
            // Transparent plane that still receives shadows — approximate with dark translucent URP Lit.
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            var mat = new Material(shader) { name = "XRChess_ShadowCatcher" };
            var c = new Color(0f, 0f, 0f, 0.35f);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", c);
            mat.SetFloat("_Surface", 1f); // Transparent
            mat.renderQueue = (int)RenderQueue.Transparent;
            return mat;
        }
    }
}
