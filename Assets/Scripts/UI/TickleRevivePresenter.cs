using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace WormWake
{
    /// <summary>
    /// Fatal-hit rewarded-ad revive prompt ("Tickle", GDD p. 12):
    /// upfront reward disclosure, free refusal, once per run.
    /// </summary>
    public class TickleRevivePresenter : MonoBehaviour
    {
        [SerializeField] private TextMeshProUGUI titleText;
        [SerializeField] private TextMeshProUGUI disclosureText;
        [SerializeField] private TextMeshProUGUI relicsText;
        [SerializeField] private Button tickleButton;
        [SerializeField] private Button declineButton;

        [SerializeField] private GameObject backdropDim;

        private Action _onAccept;
        private Action _onDecline;

        public Button TickleButton => tickleButton;
        public Button DeclineButton => declineButton;

        public void Configure(
            TextMeshProUGUI title,
            TextMeshProUGUI disclosure,
            TextMeshProUGUI relics,
            Button tickleBtn,
            Button declineBtn)
        {
            titleText = title;
            disclosureText = disclosure;
            relicsText = relics;
            tickleButton = tickleBtn;
            declineButton = declineBtn;
            Wire();
        }

        private void Awake() => Wire();

        private void Wire()
        {
            if (tickleButton != null)
            {
                tickleButton.onClick.RemoveAllListeners();
                tickleButton.onClick.AddListener(HandleAccept);
            }
            if (declineButton != null)
            {
                declineButton.onClick.RemoveAllListeners();
                declineButton.onClick.AddListener(HandleDecline);
            }
        }

        public void Show(int savedRelicsCount, string disclosure, Action onAccept, Action onDecline)
        {
            _onAccept = onAccept;
            _onDecline = onDecline;

            if (titleText != null) titleText.text = "TICKLE MABEL?";
            if (disclosureText != null) disclosureText.text = disclosure;
            if (relicsText != null)
            {
                relicsText.text = savedRelicsCount > 0
                    ? $"KEEP ALL {savedRelicsCount} SAVED RELIC{(savedRelicsCount == 1 ? "" : "S")}!"
                    : "ONE FREE SNEEZE OUT WITH +1 CANTEEN";
            }

            if (backdropDim != null) backdropDim.SetActive(true);
            gameObject.SetActive(true);
        }

        public void Hide()
        {
            _onAccept = null;
            _onDecline = null;
            if (backdropDim != null) backdropDim.SetActive(false);
            gameObject.SetActive(false);
        }

        private void HandleAccept()
        {
            var cb = _onAccept;
            Hide();
            cb?.Invoke();
        }

        private void HandleDecline()
        {
            var cb = _onDecline;
            Hide();
            cb?.Invoke();
        }
    }
}
