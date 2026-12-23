using System.Threading;
using System.Threading.Tasks;

namespace XRChess.Core
{
    public enum EngineDifficulty
    {
        Easy = 0,
        Medium = 1,
        Hard = 2
    }

    public sealed class EngineMoveRequest
    {
        public string Fen { get; set; }
        public EngineDifficulty Difficulty { get; set; } = EngineDifficulty.Medium;
        public int MoveTimeMs { get; set; } = 500;
    }

    public sealed class EngineMoveResult
    {
        public bool Success { get; set; }
        public string UciMove { get; set; }
        public string EngineName { get; set; }
        public string Error { get; set; }
    }

    public interface IChessEngine
    {
        string Name { get; }
        bool IsAvailable { get; }
        Task<EngineMoveResult> GetBestMoveAsync(EngineMoveRequest request, CancellationToken cancellationToken = default);
        void Dispose();
    }
}
