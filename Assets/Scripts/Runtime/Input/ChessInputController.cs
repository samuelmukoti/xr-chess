using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using XRChess.BoardView;
using XRChess.Core;

namespace XRChess.Input
{
    /// <summary>
    /// Pinch-grab (XRI), tap-to-select, and puck/trackpad cursor fallbacks.
    /// </summary>
    public class ChessInputController : MonoBehaviour
    {
        [SerializeField] ChessBoardView boardView;
        [SerializeField] Camera eventCamera;

        Game _game;
        System.Func<bool> _isPlayerTurn;
        System.Action<Move> _onPlayerMove;

        int? _selectedSquare;
        ChessPieceView _heldPiece;
        int _heldFrom = -1;
        Vector3 _heldHome;

        public void Configure(Game game, ChessBoardView view, System.Func<bool> isPlayerTurn, System.Action<Move> onPlayerMove)
        {
            _game = game;
            boardView = view;
            _isPlayerTurn = isPlayerTurn;
            _onPlayerMove = onPlayerMove;
        }

        void OnEnable()
        {
            // Subscribe to grab events on pieces as they spawn by polling select enter on XR.
        }

        void Update()
        {
            if (_game == null || boardView == null) return;
            if (_isPlayerTurn != null && !_isPlayerTurn()) return;

            HandleMouseFallback();
            HandleHeldPieceSnapPreview();
        }

        void HandleMouseFallback()
        {
            // Editor / puck-emulation: click to select, click square to move.
            if (Mouse.current == null) return;
            if (!Mouse.current.leftButton.wasPressedThisFrame) return;

            Camera cam = eventCamera != null ? eventCamera : Camera.main;
            if (cam == null) return;
            Ray ray = cam.ScreenPointToRay(Mouse.current.position.ReadValue());
            if (!Physics.Raycast(ray, out RaycastHit hit, 10f)) return;

            var piece = hit.collider.GetComponentInParent<ChessPieceView>();
            if (piece != null)
            {
                SelectSquare(piece.SquareIndex);
                return;
            }

            // Hit board plane via nearest square from hit point in board space
            Vector3 local = boardView.transform.InverseTransformPoint(hit.point);
            int sq = boardView.LocalToSquare(local);
            if (_selectedSquare.HasValue)
                TryMoveSelectedTo(sq);
        }

        public void SelectSquare(int square)
        {
            if (_game == null) return;
            Piece p = _game.Board.GetPiece(square);
            if (!p.IsNone && p.Color == _game.SideToMove)
            {
                _selectedSquare = square;
                var moves = _game.Board.GenerateLegalMovesFrom(square);
                boardView.ShowLegalHighlights(moves);
            }
            else if (_selectedSquare.HasValue)
            {
                TryMoveSelectedTo(square);
            }
        }

        void TryMoveSelectedTo(int to)
        {
            if (!_selectedSquare.HasValue) return;
            int from = _selectedSquare.Value;
            foreach (Move m in _game.Board.GenerateLegalMovesFrom(from))
            {
                if (m.To == to)
                {
                    // Prefer queen promotion by default.
                    if (m.IsPromotion && m.Promotion != PieceType.Queen) continue;
                    ClearSelection();
                    _onPlayerMove?.Invoke(m);
                    return;
                }
            }
            ClearSelection();
        }

        public void OnPieceGrabbed(ChessPieceView piece)
        {
            if (_game == null || piece == null) return;
            if (_isPlayerTurn != null && !_isPlayerTurn()) return;
            if (piece.Piece.Color != _game.SideToMove) return;

            _heldPiece = piece;
            _heldFrom = piece.SquareIndex;
            _heldHome = piece.HomeLocalPosition;
            var moves = _game.Board.GenerateLegalMovesFrom(_heldFrom);
            boardView.ShowLegalHighlights(moves);
        }

        public void OnPieceReleased(ChessPieceView piece)
        {
            if (piece == null || _heldPiece != piece) return;
            Vector3 local = boardView.transform.InverseTransformPoint(piece.transform.position);
            int nearest = boardView.LocalToSquare(local);

            Move? chosen = null;
            float best = float.MaxValue;
            foreach (Move m in _game.Board.GenerateLegalMovesFrom(_heldFrom))
            {
                if (m.IsPromotion && m.Promotion != PieceType.Queen) continue;
                Vector3 target = boardView.SquareToLocal(m.To);
                float d = Vector2.Distance(new Vector2(local.x, local.z), new Vector2(target.x, target.z));
                if (d < best)
                {
                    best = d;
                    chosen = m;
                }
            }

            boardView.ClearHighlights();
            const float snapRadius = 0.08f;
            if (chosen.HasValue && best <= snapRadius * (boardView.BoardWidth / 0.7f))
            {
                var move = chosen.Value;
                _heldPiece = null;
                _onPlayerMove?.Invoke(move);
            }
            else
            {
                piece.transform.localPosition = _heldHome;
                piece.transform.localRotation = Quaternion.identity;
                _heldPiece = null;
            }
        }

        void HandleHeldPieceSnapPreview()
        {
            // Highlights already shown on grab; could pulse nearest square here.
        }

        public void ClearSelection()
        {
            _selectedSquare = null;
            boardView?.ClearHighlights();
        }

        /// <summary>Panel / puck button: select by algebraic, e.g. "e2".</summary>
        public void PanelSelectSquare(string algebraic)
        {
            if (Square.TryParse(algebraic, out int sq))
                SelectSquare(sq);
        }
    }
}
