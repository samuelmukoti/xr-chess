using UnityEngine;
using UnityEngine.UI;
using XRChess.Core;

namespace XRChess.UI
{
    /// <summary>
    /// Floating world-space panel: difficulty, new game, undo, re-place, turn/status.
    /// Bright text for additive optical see-through readability.
    /// </summary>
    public class GameHudPanel : MonoBehaviour
    {
        [SerializeField] Text statusText;
        [SerializeField] Text engineText;
        [SerializeField] Text difficultyText;

        System.Action _onNewGame;
        System.Action _onUndo;
        System.Action _onRePlace;
        System.Action<EngineDifficulty> _onDifficulty;

        EngineDifficulty _difficulty = EngineDifficulty.Medium;

        public EngineDifficulty Difficulty => _difficulty;

        public void Bind(System.Action onNewGame, System.Action onUndo, System.Action onRePlace,
            System.Action<EngineDifficulty> onDifficulty)
        {
            _onNewGame = onNewGame;
            _onUndo = onUndo;
            _onRePlace = onRePlace;
            _onDifficulty = onDifficulty;
            EnsureUi();
            RefreshDifficultyLabel();
        }

        public void SetStatus(string status, string engineName)
        {
            EnsureUi();
            if (statusText != null) statusText.text = status;
            if (engineText != null) engineText.text = $"Engine: {engineName}";
        }

        void EnsureUi()
        {
            if (statusText != null) return;

            var canvas = gameObject.GetComponent<Canvas>();
            if (canvas == null)
            {
                canvas = gameObject.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                canvas.worldCamera = Camera.main;
                gameObject.AddComponent<CanvasScaler>();
                gameObject.AddComponent<GraphicRaycaster>();
                var rt = GetComponent<RectTransform>();
                rt.sizeDelta = new Vector2(800, 480);
                transform.localScale = Vector3.one * 0.0012f;
            }

            statusText = CreateLabel("Status", new Vector2(0, 160), 36);
            engineText = CreateLabel("Engine", new Vector2(0, 100), 28);
            difficultyText = CreateLabel("Difficulty", new Vector2(0, 40), 28);

            CreateButton("New Game", new Vector2(-220, -80), () => _onNewGame?.Invoke());
            CreateButton("Undo", new Vector2(0, -80), () => _onUndo?.Invoke());
            CreateButton("Re-place", new Vector2(220, -80), () => _onRePlace?.Invoke());
            CreateButton("Easy", new Vector2(-220, -180), () => SetDifficulty(EngineDifficulty.Easy));
            CreateButton("Medium", new Vector2(0, -180), () => SetDifficulty(EngineDifficulty.Medium));
            CreateButton("Hard", new Vector2(220, -180), () => SetDifficulty(EngineDifficulty.Hard));
        }

        void SetDifficulty(EngineDifficulty d)
        {
            _difficulty = d;
            RefreshDifficultyLabel();
            _onDifficulty?.Invoke(d);
        }

        void RefreshDifficultyLabel()
        {
            if (difficultyText != null)
                difficultyText.text = $"Difficulty: {_difficulty}";
        }

        Text CreateLabel(string name, Vector2 pos, int fontSize)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var text = go.AddComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (text.font == null) text.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            text.fontSize = fontSize;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = new Color(1f, 1f, 1f, 1f);
            text.text = name;
            var rt = text.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(700, 60);
            rt.anchoredPosition = pos;
            return text;
        }

        void CreateButton(string label, Vector2 pos, System.Action onClick)
        {
            var go = new GameObject(label);
            go.transform.SetParent(transform, false);
            var image = go.AddComponent<Image>();
            image.color = new Color(0.15f, 0.35f, 0.55f, 0.85f);
            var button = go.AddComponent<Button>();
            button.onClick.AddListener(() => onClick?.Invoke());
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(200, 70);
            rt.anchoredPosition = pos;

            var textGo = new GameObject("Label");
            textGo.transform.SetParent(go.transform, false);
            var text = textGo.AddComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (text.font == null) text.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            text.fontSize = 28;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            text.text = label;
            var trt = text.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = Vector2.zero;
            trt.offsetMax = Vector2.zero;
        }
    }
}
