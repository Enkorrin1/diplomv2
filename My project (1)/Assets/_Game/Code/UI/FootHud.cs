using System.Text;
using Game.Items;
using Game.Player;
using TMPro;
using UnityEngine;

namespace Game.UI
{
    /// <summary>Только показывает прицел, подсказку, руки и карманы пешего игрока.</summary>
    public class FootHud : MonoBehaviour
    {
        [SerializeField] TMP_Text crosshair;
        [SerializeField] TMP_Text prompt;
        [SerializeField] TMP_Text inventory;

        readonly StringBuilder text = new();

        public void Configure(TMP_Text crosshairText, TMP_Text promptText, TMP_Text inventoryText)
        {
            crosshair = crosshairText;
            prompt = promptText;
            inventory = inventoryText;
        }

        void Update()
        {
            var avatar = PlayerAvatar.Local;
            if (avatar == null)
            {
                crosshair.text = prompt.text = inventory.text = "";
                return;
            }

            var interactor = avatar.GetComponent<FootInteractor>();
            crosshair.text = avatar.OnFoot ? "·" : "";
            prompt.text = interactor.Prompt;

            text.Clear();
            var hands = interactor.InHands();
            if (hands != null) text.Append("В руках: ").Append(hands.Title).Append('\n');

            // В машине карманы показываются, только если в них что-то есть.
            bool any = false;
            var pockets = new StringBuilder();
            for (int i = 0; i < ItemRules.Pockets; i++)
            {
                var item = interactor.InPocket(i);
                any |= item != null;
                bool selected = avatar.OnFoot && interactor.Selected == i;
                pockets.Append(selected ? "[" : " ").Append(i + 1).Append(": ")
                    .Append(item != null ? item.Title : "—")
                    .Append(selected ? "]  " : "   ");
            }
            if (avatar.OnFoot || any) text.Append(pockets);
            if (avatar.OnFoot && interactor.Active() != null) text.Append("\n[Q] положить   [G] бросить");
            inventory.text = text.ToString();
        }
    }
}
