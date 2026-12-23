using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace XRChess.Core
{
    /// <summary>
    /// Shallow alpha-beta search used when Stockfish is unavailable.
    /// </summary>
    public sealed class FallbackEngine : IChessEngine
    {
        static readonly int[] PieceValue =
        {
            0, 100, 320, 330, 500, 900, 20000
        };

        // Piece-square tables (white perspective; flip for black).
        static readonly int[] PawnTable =
        {
            0,  0,  0,  0,  0,  0,  0,  0,
            50, 50, 50, 50, 50, 50, 50, 50,
            10, 10, 20, 30, 30, 20, 10, 10,
            5,  5, 10, 25, 25, 10,  5,  5,
            0,  0,  0, 20, 20,  0,  0,  0,
            5, -5,-10,  0,  0,-10, -5,  5,
            5, 10, 10,-20,-20, 10, 10,  5,
            0,  0,  0,  0,  0,  0,  0,  0
        };

        static readonly int[] KnightTable =
        {
            -50,-40,-30,-30,-30,-30,-40,-50,
            -40,-20,  0,  0,  0,  0,-20,-40,
            -30,  0, 10, 15, 15, 10,  0,-30,
            -30,  5, 15, 20, 20, 15,  5,-30,
            -30,  0, 15, 20, 20, 15,  0,-30,
            -30,  5, 10, 15, 15, 10,  5,-30,
            -40,-20,  0,  5,  5,  0,-20,-40,
            -50,-40,-30,-30,-30,-30,-40,-50
        };

        public string Name => "FallbackAlphaBeta";
        public bool IsAvailable => true;

        public Task<EngineMoveResult> GetBestMoveAsync(EngineMoveRequest request, CancellationToken cancellationToken = default)
        {
            return Task.Run(() =>
            {
                try
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var board = new Board(request.Fen);
                    int depth = DepthFor(request.Difficulty);
                    Move best = FindBestMove(board, depth, cancellationToken);
                    if (best.IsNull || best.MovingType == PieceType.None)
                    {
                        var legal = board.GenerateLegalMoves();
                        if (legal.Count == 0)
                            return new EngineMoveResult { Success = false, EngineName = Name, Error = "No legal moves" };
                        best = legal[0];
                    }
                    return new EngineMoveResult
                    {
                        Success = true,
                        UciMove = best.ToUci(),
                        EngineName = Name
                    };
                }
                catch (Exception ex)
                {
                    return new EngineMoveResult { Success = false, EngineName = Name, Error = ex.Message };
                }
            }, cancellationToken);
        }

        public void Dispose() { }

        static int DepthFor(EngineDifficulty d)
        {
            switch (d)
            {
                case EngineDifficulty.Easy: return 2;
                case EngineDifficulty.Hard: return 4;
                default: return 3;
            }
        }

        Move FindBestMove(Board board, int depth, CancellationToken ct)
        {
            var moves = board.GenerateLegalMoves();
            if (moves.Count == 0) return Move.Null;

            OrderMoves(moves);
            Move best = moves[0];
            int bestScore = int.MinValue + 1;
            int alpha = int.MinValue + 1;
            int beta = int.MaxValue - 1;

            foreach (Move m in moves)
            {
                ct.ThrowIfCancellationRequested();
                board.MakeMove(m);
                int score = -AlphaBeta(board, depth - 1, -beta, -alpha, ct);
                board.UnmakeMove();
                if (score > bestScore)
                {
                    bestScore = score;
                    best = m;
                }
                if (score > alpha) alpha = score;
            }
            return best;
        }

        int AlphaBeta(Board board, int depth, int alpha, int beta, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            var result = board.GetResult();
            if (result == GameResult.Checkmate)
                return -200000 + (4 - depth);
            if (result != GameResult.Ongoing)
                return 0;

            if (depth <= 0)
                return Evaluate(board);

            var moves = board.GenerateLegalMoves();
            if (moves.Count == 0) return board.IsInCheck(board.SideToMove) ? -200000 : 0;

            OrderMoves(moves);
            foreach (Move m in moves)
            {
                board.MakeMove(m);
                int score = -AlphaBeta(board, depth - 1, -beta, -alpha, ct);
                board.UnmakeMove();
                if (score >= beta) return beta;
                if (score > alpha) alpha = score;
            }
            return alpha;
        }

        static void OrderMoves(List<Move> moves)
        {
            moves.Sort((a, b) =>
            {
                int sa = a.IsCapture ? 1000 + PieceValue[(int)a.CapturedType] : 0;
                int sb = b.IsCapture ? 1000 + PieceValue[(int)b.CapturedType] : 0;
                if (a.IsPromotion) sa += 800;
                if (b.IsPromotion) sb += 800;
                return sb.CompareTo(sa);
            });
        }

        static int Evaluate(Board board)
        {
            int score = 0;
            for (int sq = 0; sq < 64; sq++)
            {
                Piece p = board.GetPiece(sq);
                if (p.IsNone) continue;
                int value = PieceValue[(int)p.Type] + Pst(p, sq);
                score += p.IsWhite ? value : -value;
            }
            return board.SideToMove == PieceColor.White ? score : -score;
        }

        static int Pst(Piece p, int sq)
        {
            int idx = p.IsWhite ? sq : Mirror(sq);
            switch (p.Type)
            {
                case PieceType.Pawn: return PawnTable[63 - idx];
                case PieceType.Knight: return KnightTable[63 - idx];
                default: return 0;
            }
        }

        static int Mirror(int sq) => Square.FromFileRank(Square.File(sq), 7 - Square.Rank(sq));
    }
}
