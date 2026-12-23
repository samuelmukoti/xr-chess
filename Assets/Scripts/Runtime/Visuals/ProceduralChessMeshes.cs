using UnityEngine;

namespace XRChess.Visuals
{
    /// <summary>
    /// Clean lathe-style procedural Staunton-ish meshes used when GLB assets are unavailable.
    /// </summary>
    public static class ProceduralChessMeshes
    {
        public static Mesh CreateBoard(float size, float thickness)
        {
            var mesh = new Mesh { name = "ChessBoard" };
            float h = thickness * 0.5f;
            float s = size * 0.5f;
            var verts = new Vector3[]
            {
                new Vector3(-s, 0, -s), new Vector3(s, 0, -s), new Vector3(s, 0, s), new Vector3(-s, 0, s),
                new Vector3(-s, -thickness, -s), new Vector3(s, -thickness, -s),
                new Vector3(s, -thickness, s), new Vector3(-s, -thickness, s)
            };
            var tris = new int[]
            {
                0, 2, 1, 0, 3, 2,
                4, 5, 6, 4, 6, 7,
                0, 1, 5, 0, 5, 4,
                1, 2, 6, 1, 6, 5,
                2, 3, 7, 2, 7, 6,
                3, 0, 4, 3, 4, 7
            };
            mesh.vertices = verts;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh CreatePawn() => Lathe(new[]
        {
            new Vector2(0.00f, 0.00f),
            new Vector2(0.22f, 0.00f),
            new Vector2(0.20f, 0.06f),
            new Vector2(0.10f, 0.10f),
            new Vector2(0.09f, 0.28f),
            new Vector2(0.14f, 0.34f),
            new Vector2(0.10f, 0.40f),
            new Vector2(0.00f, 0.42f)
        }, 16);

        public static Mesh CreateKnight() => Lathe(new[]
        {
            new Vector2(0.00f, 0.00f),
            new Vector2(0.24f, 0.00f),
            new Vector2(0.20f, 0.08f),
            new Vector2(0.12f, 0.14f),
            new Vector2(0.14f, 0.36f),
            new Vector2(0.18f, 0.48f),
            new Vector2(0.10f, 0.56f),
            new Vector2(0.00f, 0.58f)
        }, 16);

        public static Mesh CreateBishop() => Lathe(new[]
        {
            new Vector2(0.00f, 0.00f),
            new Vector2(0.24f, 0.00f),
            new Vector2(0.20f, 0.08f),
            new Vector2(0.10f, 0.14f),
            new Vector2(0.11f, 0.42f),
            new Vector2(0.14f, 0.52f),
            new Vector2(0.08f, 0.58f),
            new Vector2(0.00f, 0.62f)
        }, 16);

        public static Mesh CreateRook() => Lathe(new[]
        {
            new Vector2(0.00f, 0.00f),
            new Vector2(0.26f, 0.00f),
            new Vector2(0.22f, 0.08f),
            new Vector2(0.14f, 0.12f),
            new Vector2(0.14f, 0.42f),
            new Vector2(0.20f, 0.46f),
            new Vector2(0.20f, 0.52f),
            new Vector2(0.00f, 0.52f)
        }, 16);

        public static Mesh CreateQueen() => Lathe(new[]
        {
            new Vector2(0.00f, 0.00f),
            new Vector2(0.28f, 0.00f),
            new Vector2(0.24f, 0.08f),
            new Vector2(0.12f, 0.14f),
            new Vector2(0.12f, 0.48f),
            new Vector2(0.18f, 0.56f),
            new Vector2(0.10f, 0.64f),
            new Vector2(0.00f, 0.68f)
        }, 18);

        public static Mesh CreateKing() => Lathe(new[]
        {
            new Vector2(0.00f, 0.00f),
            new Vector2(0.28f, 0.00f),
            new Vector2(0.24f, 0.08f),
            new Vector2(0.12f, 0.14f),
            new Vector2(0.12f, 0.50f),
            new Vector2(0.16f, 0.58f),
            new Vector2(0.08f, 0.66f),
            new Vector2(0.06f, 0.72f),
            new Vector2(0.00f, 0.74f)
        }, 18);

        public static Mesh ForType(XRChess.Core.PieceType type)
        {
            switch (type)
            {
                case XRChess.Core.PieceType.Pawn: return CreatePawn();
                case XRChess.Core.PieceType.Knight: return CreateKnight();
                case XRChess.Core.PieceType.Bishop: return CreateBishop();
                case XRChess.Core.PieceType.Rook: return CreateRook();
                case XRChess.Core.PieceType.Queen: return CreateQueen();
                case XRChess.Core.PieceType.King: return CreateKing();
                default: return CreatePawn();
            }
        }

        static Mesh Lathe(Vector2[] profile, int segments)
        {
            int rings = profile.Length;
            var verts = new Vector3[rings * segments];
            var norms = new Vector3[verts.Length];
            var tris = new int[(rings - 1) * segments * 6];

            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < segments; s++)
                {
                    float a = (s / (float)segments) * Mathf.PI * 2f;
                    float x = profile[r].x * Mathf.Cos(a);
                    float z = profile[r].x * Mathf.Sin(a);
                    int i = r * segments + s;
                    verts[i] = new Vector3(x, profile[r].y, z);
                    norms[i] = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)).normalized;
                }
            }

            int t = 0;
            for (int r = 0; r < rings - 1; r++)
            {
                for (int s = 0; s < segments; s++)
                {
                    int s2 = (s + 1) % segments;
                    int i0 = r * segments + s;
                    int i1 = r * segments + s2;
                    int i2 = (r + 1) * segments + s;
                    int i3 = (r + 1) * segments + s2;
                    tris[t++] = i0; tris[t++] = i2; tris[t++] = i1;
                    tris[t++] = i1; tris[t++] = i2; tris[t++] = i3;
                }
            }

            var mesh = new Mesh { name = "LathePiece" };
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
