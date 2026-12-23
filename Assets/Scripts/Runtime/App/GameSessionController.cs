using System.Threading;
using UnityEngine;
using XRChess.Audio;
using XRChess.BoardView;
using XRChess.Core;
using XRChess.Engine;
using XRChess.Input;
using XRChess.Placement;
using XRChess.UI;

namespace XRChess.App
{
    /// <summary>
    /// Owns the game loop: player moves, engine replies, undo, new game, HUD.
    /// </summary>
    public class GameSessionController : MonoBehaviour
    {
        [SerializeField] ChessBoardView boardView;
        [SerializeField] ChessInputController inputController;
        [SerializeField] BoardPlacementController placement;
        [SerializeField] GameHudPanel hud;
        [SerializeField] ChessAudioHooks audioHooks;
        [SerializeField] bool playerPlaysWhite = true;
        [SerializeField] int engineMoveTimeMs = 600;

        Game _game;
        EngineService _engines;
        EngineDifficulty _difficulty = EngineDifficulty.Medium;
        CancellationTokenSource _engineCts;
        bool _engineThinking;
        bool _animating;

        public Game Game => _game;
        public bool IsPlayerTurn =>
            !_engineThinking && !_animating && !_game.IsGameOver &&
            ((_game.SideToMove == PieceColor.White) == playerPlaysWhite);

        /// <summary>True when an update prompt will not interrupt active play.</summary>
        public bool IsSafeToPromptUpdate =>
            _game != null && !_engineThinking && !_animating &&
            (_game.IsGameOver || IsAtStartPosition());

        bool IsAtStartPosition()
        {
            // Fresh game: white to move, fullmove 1, halfmove 0, starting material fen prefix.
            string fen = _game.ToFen();
            return fen.StartsWith("rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w ", System.StringComparison.Ordinal);
        }

        public void Configure(ChessBoardView board, ChessInputController input, BoardPlacementController place,
            GameHudPanel panel, ChessAudioHooks audio)
        {
            boardView = board;
            inputController = input;
            placement = place;
            hud = panel;
            audioHooks = audio;
        }

        void Start()
        {
            _game = new Game();
            _engines = new EngineService();
            EngineService.EnsureAndroidBinaryExecutable();
            _engines.Initialize();

            if (boardView == null) boardView = FindFirstObjectByType<ChessBoardView>();
            if (inputController == null) inputController = FindFirstObjectByType<ChessInputController>();
            if (placement == null) placement = FindFirstObjectByType<BoardPlacementController>();
            if (hud == null) hud = FindFirstObjectByType<GameHudPanel>();
            if (audioHooks == null) audioHooks = FindFirstObjectByType<ChessAudioHooks>();

            boardView.Initialize(_game);
            inputController.Configure(_game, boardView, () => IsPlayerTurn, OnPlayerMove);
            hud.Bind(NewGame, Undo, () => placement.RePlace(), d => _difficulty = d);
            _difficulty = hud.Difficulty;

            if (placement != null)
            {
                placement.PlacementConfirmed += () => RefreshHud();
            }

            RefreshHud();
        }

        void OnDestroy()
        {
            _engineCts?.Cancel();
            _engines?.Dispose();
        }

        void OnPlayerMove(Move move)
        {
            if (!IsPlayerTurn) return;
            if (!_game.TryPlay(move)) return;

            audioHooks?.PlayPlace(boardView.transform.TransformPoint(boardView.SquareToLocal(move.To)));
            if (move.IsCapture)
                audioHooks?.PlayCapture(boardView.transform.TransformPoint(boardView.SquareToLocal(move.To)));

            _animating = true;
            boardView.AnimateMove(move.From, move.To, () =>
            {
                _animating = false;
                boardView.RefreshFromGame();
                RefreshHud();
                if (_game.IsInCheck) audioHooks?.PlayCheck(boardView.transform.position);
                if (_game.IsGameOver)
                {
                    audioHooks?.PlayGameOver(boardView.transform.position);
                    return;
                }
                RequestEngineMove();
            });
        }

        async void RequestEngineMove()
        {
            if (_game.IsGameOver || IsPlayerTurn) return;
            _engineThinking = true;
            RefreshHud();
            _engineCts?.Cancel();
            _engineCts = new CancellationTokenSource();

            try
            {
                string fenBefore = _game.ToFen();
                var result = await _engines.GetBestMoveAsync(fenBefore, _difficulty, engineMoveTimeMs, _engineCts.Token);
                if (!result.Success)
                {
                    Debug.LogWarning($"[XRChess] Engine move failed: {result.Error}");
                    return;
                }

                // Resolve against the position we sent before applying.
                var probe = new Board(fenBefore);
                if (!probe.TryFindMove(result.UciMove, out Move played) || !_game.TryPlay(played))
                {
                    Debug.LogWarning($"[XRChess] Engine UCI not legal: {result.UciMove}");
                    return;
                }

                _engineThinking = false;
                _animating = true;
                boardView.AnimateMove(played.From, played.To, () =>
                {
                    _animating = false;
                    boardView.RefreshFromGame();
                    audioHooks?.PlayPlace(boardView.transform.TransformPoint(boardView.SquareToLocal(played.To)));
                    if (played.IsCapture)
                        audioHooks?.PlayCapture(boardView.transform.position);
                    if (_game.IsInCheck) audioHooks?.PlayCheck(boardView.transform.position);
                    if (_game.IsGameOver) audioHooks?.PlayGameOver(boardView.transform.position);
                    RefreshHud();
                });
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"[XRChess] Engine turn error: {ex.Message}");
                _engineThinking = false;
                RefreshHud();
            }
        }

        public void NewGame()
        {
            _engineCts?.Cancel();
            _engineThinking = false;
            _animating = false;
            _game.NewGame();
            boardView.RefreshFromGame();
            inputController.ClearSelection();
            RefreshHud();
        }

        public void Undo()
        {
            if (_engineThinking) return;
            // Undo player + engine reply when possible
            if (_game.Undo())
            {
                if (playerPlaysWhite && _game.SideToMove == PieceColor.Black)
                    _game.Undo();
                else if (!playerPlaysWhite && _game.SideToMove == PieceColor.White)
                    _game.Undo();
            }
            boardView.RefreshFromGame();
            inputController.ClearSelection();
            RefreshHud();
        }

        void RefreshHud()
        {
            string status = _game.StatusText();
            if (_engineThinking) status = "Computer thinking…";
            if (placement != null && !placement.IsBoardPlaced)
                status = $"Place the board ({placement.State})";
            hud?.SetStatus(status, _engines?.ActiveEngineName ?? "—");
        }
    }
}
