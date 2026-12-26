using UnityEngine;
using UnityEngine.UI;

namespace TomatoSlam
{
    /// <summary>A panel opened by one button and closed by another (e.g. CONTROLS in the lobby). Normal scene objects.</summary>
    public class MenuPopup : MonoBehaviour
    {
        public Button openButton, closeButton;
        public GameObject panel;

        void Start()
        {
            if (panel != null) panel.SetActive(false);
            Hook(openButton, true);
            Hook(closeButton, false);
        }

        void Hook(Button b, bool show)
        {
            if (b == null) return;
            b.onClick.AddListener(UISfx.Pop);
            b.onClick.AddListener(() => { if (panel != null) panel.SetActive(show); });
        }
    }
}
