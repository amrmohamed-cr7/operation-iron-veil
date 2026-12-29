using IronVeil.Core;
using UnityEngine;
using UnityEngine.UI;

namespace IronVeil.UI
{
    /// <summary>Shows the paused state and the resume affordance. Uses unscaled time.</summary>
    public sealed class PausePanel : MonoBehaviour
    {
        [SerializeField] private GameObject panelRoot;
        [SerializeField] private Text messageLabel;
        [SerializeField] private GameManager gameManager;

        private void Awake()
        {
            if (gameManager == null)
            {
                gameManager = FindObjectOfType<GameManager>();
            }

            if (panelRoot == null)
            {
                panelRoot = gameObject;
            }

            if (gameManager != null)
            {
                gameManager.StateChanged += OnStateChanged;
                OnStateChanged(gameManager.State);
            }
            else
            {
                panelRoot.SetActive(false);
            }
        }

        private void OnDestroy()
        {
            if (gameManager != null)
            {
                gameManager.StateChanged -= OnStateChanged;
            }
        }

        private void OnStateChanged(GameState state)
        {
            bool paused = state == GameState.Paused;

            if (panelRoot != null)
            {
                panelRoot.SetActive(paused);
            }

            if (paused && messageLabel != null)
            {
                messageLabel.text = "PAUSED";
            }
        }
    }
}
