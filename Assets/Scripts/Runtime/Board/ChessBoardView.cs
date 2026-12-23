using System.Collections.Generic;
using UnityEngine;
using XRChess.Core;
using XRChess.Visuals;

namespace XRChess.Board
{
    public class ChessBoardView : MonoBehaviour
    {
        [SerializeField] float boardWidth = 0.7f;
        [SerializeField] float pieceScale = 0.055f;

        readonly Dictionary<int, ChessPieceView> _pieces = new Dictionary<int, ChessPieceView>();
        readonly List<GameObject> _squareHighlights = new List<GameObject>();
        readonly Dictionary<PieceType, Mesh> _meshCache = new Dictionary<PieceType, Mesh>();

        Transform _piecesRoot;
        Transform _squaresRoot;
        Transform _highlightRoot;
        GameObject _shadowCatcher;
        Game _game;

        public float BoardWidth
        {
            get => boardWidth;
            set
            {
                boardWidth = Mathf.Clamp(value, 0.4f, 1.2f);
                RebuildSquares();
                RefreshFromGame();
            }
        }

        public float SquareSize => boardWidth / 8f;
        public Transform PiecesRoot => _piecesRoot;

        public void Initialize(Game game)
        {
            _game = game;
            EnsureHierarchy();
            RebuildSquares();
            RebuildPieces();
        }

        void EnsureHierarchy()
        {
            if (_squaresRoot == null)
            {
                var sq = new GameObject("Squares");
                sq.transform.SetParent(transform, false);
                _squaresRoot = sq.transform;
            }
            if (_piecesRoot == null)
            {
                var p = new GameObject("Pieces");
                p.transform.SetParent(transform, false);
                _piecesRoot = p.transform;
            }
            if (_highlightRoot == null)
            {
                var h = new GameObject("Highlights");
                h.transform.SetParent(transform, false);
                _highlightRoot = h.transform;
            }
            if (_shadowCatcher == null)
            {
                _shadowCatcher = GameObject.CreatePrimitive(PrimitiveType.Quad);
                _shadowCatcher.name = "ShadowCatcher";
                _shadowCatcher.transform.SetParent(transform, false);
                _shadowCatcher.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                _shadowCatcher.transform.localPosition = new Vector3(0f, 0.001f, 0f);
                DestroyCollider(_shadowCatcher);
                _shadowCatcher.GetComponent<MeshRenderer>().sharedMaterial = ChessMaterials.ShadowCatcherMat;
            }
            _shadowCatcher.transform.localScale = new Vector3(boardWidth * 1.05f, boardWidth * 1.05f, 1f);
        }

        void RebuildSquares()
        {
            EnsureHierarchy();
            for (int i = _squaresRoot.childCount - 1; i >= 0; i--)
                DestroyImmediateSafe(_squaresRoot.GetChild(i).gameObject);

            float size = SquareSize;
            for (int rank = 0; rank < 8; rank++)
            for (int file = 0; file < 8; file++)
            {
                bool light = ((file + rank) & 1) == 1;
                var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
                go.name = $"Square_{Square.ToAlgebraic(Square.FromFileRank(file, rank))}";
                go.transform.SetParent(_squaresRoot, false);
                go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                go.transform.localScale = new Vector3(size * 0.98f, size * 0.98f, 1f);
                go.transform.localPosition = SquareToLocal(Square.FromFileRank(file, rank)) + new Vector3(0f, 0.002f, 0f);
                DestroyCollider(go);
                go.GetComponent<MeshRenderer>().sharedMaterial =
                    light ? ChessMaterials.LightSquareMat : ChessMaterials.DarkSquareMat;
            }
        }

        public void RebuildPieces()
        {
            if (_game == null) return;
            EnsureHierarchy();
            foreach (var kv in _pieces)
                DestroyImmediateSafe(kv.Value.gameObject);
            _pieces.Clear();

            for (int sq = 0; sq < 64; sq++)
            {
                Piece piece = _game.Board.GetPiece(sq);
                if (piece.IsNone) continue;
                SpawnPiece(piece, sq);
            }
            UpdateCheckGlow();
        }

        public void RefreshFromGame()
        {
            RebuildPieces();
            ClearHighlights();
        }

        ChessPieceView SpawnPiece(Piece piece, int sq)
        {
            var go = new GameObject();
            go.transform.SetParent(_piecesRoot, false);
            var view = go.AddComponent<ChessPieceView>();
            Mesh mesh = GetMesh(piece.Type);
            view.Setup(piece, sq, mesh, pieceScale * (boardWidth / 0.7f));
            Vector3 pos = SquareToLocal(sq);
            pos.y = 0.003f;
            view.SetSquare(sq, pos);
            var input = FindFirstObjectByType<XRChess.Input.ChessInputController>();
            if (input != null)
            {
                view.Grabbed += input.OnPieceGrabbed;
                view.Released += input.OnPieceReleased;
            }
            _pieces[sq] = view;
            return view;
        }

        Mesh GetMesh(PieceType type)
        {
            if (_meshCache.TryGetValue(type, out Mesh m) && m != null) return m;
            m = ProceduralChessMeshes.ForType(type);
            _meshCache[type] = m;
            return m;
        }

        public Vector3 SquareToLocal(int sq)
        {
            float size = SquareSize;
            float origin = -boardWidth * 0.5f + size * 0.5f;
            return new Vector3(origin + Square.File(sq) * size, 0f, origin + Square.Rank(sq) * size);
        }

        public int LocalToSquare(Vector3 local)
        {
            float size = SquareSize;
            float origin = -boardWidth * 0.5f;
            int file = Mathf.Clamp(Mathf.FloorToInt((local.x - origin) / size), 0, 7);
            int rank = Mathf.Clamp(Mathf.FloorToInt((local.z - origin) / size), 0, 7);
            return Square.FromFileRank(file, rank);
        }

        public bool TryGetPiece(int sq, out ChessPieceView view) => _pieces.TryGetValue(sq, out view);

        public void ShowLegalHighlights(IEnumerable<Move> moves)
        {
            ClearHighlights();
            float size = SquareSize * 0.85f;
            foreach (Move m in moves)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                go.name = "Highlight";
                go.transform.SetParent(_highlightRoot, false);
                go.transform.localPosition = SquareToLocal(m.To) + new Vector3(0f, 0.004f, 0f);
                go.transform.localScale = new Vector3(size, 0.002f, size);
                DestroyCollider(go);
                go.GetComponent<MeshRenderer>().sharedMaterial = ChessMaterials.HighlightMat;
                _squareHighlights.Add(go);
            }
        }

        public void ClearHighlights()
        {
            foreach (var go in _squareHighlights)
                DestroyImmediateSafe(go);
            _squareHighlights.Clear();
        }

        public void UpdateCheckGlow()
        {
            foreach (var kv in _pieces)
                kv.Value.SetCheckGlow(false);

            if (_game == null || !_game.IsInCheck) return;
            int kingSq = _game.SideToMove == PieceColor.White
                ? _game.Board.WhiteKingSquare
                : _game.Board.BlackKingSquare;
            if (_pieces.TryGetValue(kingSq, out var king))
                king.SetCheckGlow(true);
        }

        public void AnimateMove(int from, int to, System.Action onComplete = null)
        {
            if (!_pieces.TryGetValue(from, out var piece))
            {
                onComplete?.Invoke();
                return;
            }

            if (_pieces.TryGetValue(to, out var captured))
            {
                _pieces.Remove(to);
                captured.PlayCaptureFade();
                DestroyImmediateSafe(captured.gameObject);
            }

            _pieces.Remove(from);
            _pieces[to] = piece;
            Vector3 target = SquareToLocal(to);
            target.y = 0.003f;
            StartCoroutine(Slide(piece, target, to, onComplete));
        }

        System.Collections.IEnumerator Slide(ChessPieceView piece, Vector3 localTarget, int to, System.Action done)
        {
            Vector3 start = piece.transform.localPosition;
            const float dur = 0.28f;
            float t = 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float u = Mathf.SmoothStep(0f, 1f, t / dur);
                Vector3 p = Vector3.Lerp(start, localTarget, u);
                p.y = localTarget.y + Mathf.Sin(u * Mathf.PI) * 0.03f;
                piece.transform.localPosition = p;
                yield return null;
            }
            piece.SetSquare(to, localTarget);
            UpdateCheckGlow();
            done?.Invoke();
        }

        static void DestroyCollider(GameObject go)
        {
            var col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Destroy(col);
                else DestroyImmediate(col);
            }
        }

        static void DestroyImmediateSafe(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
