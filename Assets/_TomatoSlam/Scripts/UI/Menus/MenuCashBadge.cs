using UnityEngine;
using UnityEngine.UI;

namespace TomatoSlam
{
    /// <summary>Shows the wallet on a menu cash badge (child text named "Value").</summary>
    public class MenuCashBadge : MonoBehaviour
    {
        Text value;
        int shown = int.MinValue;

        void Awake() => value = MenuKit.Find<Text>(transform, "Value");

        void Update()
        {
            int w = CashSystem.Wallet;
            if (w == shown || value == null) return;
            shown = w;
            value.text = "CASH: " + w.ToString("N0");
        }
    }
}
