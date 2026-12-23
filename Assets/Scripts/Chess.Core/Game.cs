using System;
using System.Collections.Generic;

namespace XRChess.Core
{
    /// <summary>High-level game session with undo stack and status helpers.</summary>
    public sealed class Game
    {
        readonly Board _board;
        readonly Stack<string> _fenHistory = new Stack<string>();

        public Board Board => _board;
        public PieceColor SideToMove => _board.SideToMove;
        public GameResult Result => _board.GetResult();
        public bool IsGameOver => Result != GameResult.Ongoing;
        public bool IsInCheck => _board.IsInCheck(_board.SideToMove);
        public IReadOnlyList<Move> LegalMoves => _board.GenerateLegalMoves();

        public event Action Moved;
        public event Action Undone;
        public event Action Reset;

        public Game() : this(Board.StartFen) { }

        public Game(string fen)
        {
            _board = new Board(fen);
            _fenHistory.Push(_board.ToFen());
        }

        public void NewGame(string fen = null)
        {
            _board.LoadFen(fen ?? Board.StartFen);
            _fenHistory.Clear();
            _fenHistory.Push(_board.ToFen());
            Reset?.Invoke();
        }

        public bool TryPlay(Move move)
        {
            if (IsGameOver) return false;
            foreach (Move legal in _board.GenerateLegalMoves())
            {
                if (legal == move)
                {
                    _board.MakeMove(move);
                    _fenHistory.Push(_board.ToFen());
                    Moved?.Invoke();
                    return true;
                }
            }
            return false;
        }

        public bool TryPlayUci(string uci)
        {
            if (!_board.TryFindMove(uci, out Move move)) return false;
            return TryPlay(move);
        }

        public bool TryPlay(int from, int to, PieceType promotion = PieceType.Queen)
        {
            foreach (Move m in _board.GenerateLegalMovesFrom(from))
            {
                if (m.To != to) continue;
                if (m.IsPromotion && m.Promotion != promotion) continue;
                if (!m.IsPromotion || m.Promotion == promotion)
                    return TryPlay(m);
            }
            // Default promotion to queen if caller didn't specify matching promo
            foreach (Move m in _board.GenerateLegalMovesFrom(from))
            {
                if (m.To == to && m.IsPromotion && m.Promotion == PieceType.Queen)
                    return TryPlay(m);
            }
            return false;
        }

        public bool CanUndo => _fenHistory.Count > 1;

        public bool Undo()
        {
            if (_fenHistory.Count <= 1) return false;
            _fenHistory.Pop();
            _board.LoadFen(_fenHistory.Peek());
            // Rebuild history keys by replaying is heavy; LoadFen resets internal keys.
            // Re-seed fen history consistency: board matches peek.
            Undone?.Invoke();
            return true;
        }

        public string ToFen() => _board.ToFen();

        public string StatusText()
        {
            switch (Result)
            {
                case GameResult.Checkmate:
                    return SideToMove == PieceColor.White ? "Black wins by checkmate" : "White wins by checkmate";
                case GameResult.Stalemate:
                    return "Draw by stalemate";
                case GameResult.DrawFiftyMove:
                    return "Draw by 50-move rule";
                case GameResult.DrawThreefold:
                    return "Draw by threefold repetition";
                case GameResult.DrawInsufficientMaterial:
                    return "Draw by insufficient material";
                default:
                    if (IsInCheck) return $"{SideToMove} to move — check";
                    return $"{SideToMove} to move";
            }
        }
    }
}
