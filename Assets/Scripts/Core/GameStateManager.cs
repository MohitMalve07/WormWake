using UnityEngine;

namespace WormWake
{
    /// <summary>
    /// Minimal Phase 0 scene state coordinator managing GameState transitions and pause timeScale.
    /// </summary>
    public class GameStateManager : MonoBehaviour
    {
        public static GameStateManager Instance { get; private set; }

        [SerializeField] private GameTuningConfig tuning;
        [SerializeField] private GameState initialState = GameState.MainMenu;

        public GameTuningConfig Tuning => tuning;
        public GameState CurrentState { get; private set; }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            CurrentState = initialState;
            Time.timeScale = CurrentState == GameState.Paused ? 0f : 1f;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Time.timeScale = 1f;
                Instance = null;
            }
        }

        public void SetTuning(GameTuningConfig config)
        {
            tuning = config;
        }

        public void SetState(GameState newState)
        {
            if (CurrentState == newState) return;
            CurrentState = newState;
            Time.timeScale = newState == GameState.Paused ? 0f : 1f;
            GameEvents.RaiseGameStateChanged(newState);
        }
    }
}
