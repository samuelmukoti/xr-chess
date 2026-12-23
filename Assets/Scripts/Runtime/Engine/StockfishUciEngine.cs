using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using XRChess.Core;
using Debug = UnityEngine.Debug;

namespace XRChess.Engine
{
    /// <summary>
    /// Async UCI adapter that runs Stockfish as a separate process off the main thread.
    /// Binary is never committed; see scripts/fetch-stockfish.sh.
    /// </summary>
    public sealed class StockfishUciEngine : IChessEngine
    {
        readonly string _binaryPath;
        readonly object _gate = new object();

        public string Name => "Stockfish";
        public bool IsAvailable => !string.IsNullOrEmpty(_binaryPath) && File.Exists(_binaryPath);

        public StockfishUciEngine(string binaryPath)
        {
            _binaryPath = binaryPath;
        }

        public static int SkillFor(EngineDifficulty difficulty)
        {
            switch (difficulty)
            {
                case EngineDifficulty.Easy: return 3;
                case EngineDifficulty.Hard: return 15;
                default: return 8;
            }
        }

        public Task<EngineMoveResult> GetBestMoveAsync(EngineMoveRequest request, CancellationToken cancellationToken = default)
        {
            if (!IsAvailable)
            {
                return Task.FromResult(new EngineMoveResult
                {
                    Success = false,
                    EngineName = Name,
                    Error = "Stockfish binary not found"
                });
            }

            return Task.Run(() => RunUci(request, cancellationToken), cancellationToken);
        }

        EngineMoveResult RunUci(EngineMoveRequest request, CancellationToken ct)
        {
            lock (_gate)
            {
                Process process = null;
                try
                {
                    var psi = new ProcessStartInfo
                    {
                        FileName = _binaryPath,
                        UseShellExecute = false,
                        RedirectStandardInput = true,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        CreateNoWindow = true,
                        StandardOutputEncoding = Encoding.UTF8
                    };

                    process = Process.Start(psi);
                    if (process == null)
                        return Fail("Failed to start Stockfish process");

                    var stdout = process.StandardOutput;
                    var stdin = process.StandardInput;

                    Write(stdin, "uci");
                    if (!WaitFor(stdout, "uciok", 5000, ct))
                        return Fail("Timed out waiting for uciok");

                    int skill = SkillFor(request.Difficulty);
                    Write(stdin, $"setoption name Skill Level value {skill}");
                    Write(stdin, "ucinewgame");
                    Write(stdin, $"position fen {request.Fen}");
                    Write(stdin, $"go movetime {Math.Max(50, request.MoveTimeMs)}");

                    string best = null;
                    var deadline = DateTime.UtcNow.AddMilliseconds(Math.Max(200, request.MoveTimeMs) + 5000);
                    while (DateTime.UtcNow < deadline)
                    {
                        ct.ThrowIfCancellationRequested();
                        if (stdout.EndOfStream)
                        {
                            Thread.Sleep(5);
                            continue;
                        }
                        string line = stdout.ReadLine();
                        if (line == null) break;
                        if (line.StartsWith("bestmove", StringComparison.Ordinal))
                        {
                            var parts = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                            if (parts.Length >= 2) best = parts[1];
                            break;
                        }
                    }

                    Write(stdin, "quit");
                    if (!process.WaitForExit(2000))
                    {
                        try { process.Kill(); } catch { /* ignore */ }
                    }

                    if (string.IsNullOrEmpty(best) || best == "(none)")
                        return Fail("No bestmove returned");

                    return new EngineMoveResult
                    {
                        Success = true,
                        UciMove = best,
                        EngineName = Name
                    };
                }
                catch (Exception ex)
                {
                    return Fail(ex.Message);
                }
                finally
                {
                    try
                    {
                        if (process != null && !process.HasExited)
                            process.Kill();
                        process?.Dispose();
                    }
                    catch { /* ignore */ }
                }
            }
        }

        static void Write(StreamWriter stdin, string command)
        {
            stdin.WriteLine(command);
            stdin.Flush();
        }

        static bool WaitFor(StreamReader stdout, string token, int timeoutMs, CancellationToken ct)
        {
            var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
            while (DateTime.UtcNow < deadline)
            {
                ct.ThrowIfCancellationRequested();
                if (stdout.EndOfStream)
                {
                    Thread.Sleep(5);
                    continue;
                }
                string line = stdout.ReadLine();
                if (line != null && line.IndexOf(token, StringComparison.Ordinal) >= 0)
                    return true;
            }
            return false;
        }

        static EngineMoveResult Fail(string error) => new EngineMoveResult
        {
            Success = false,
            EngineName = "Stockfish",
            Error = error
        };

        public void Dispose() { }
    }
}
