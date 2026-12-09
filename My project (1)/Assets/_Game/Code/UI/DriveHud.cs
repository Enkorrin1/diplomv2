using Game.Net;
using TMPro;
using UnityEngine;

namespace Game.UI
{
    /// <summary>Только показывает скорость и своё место в машине.</summary>
    public class DriveHud : MonoBehaviour
    {
        [SerializeField] CarCrew crew;
        [SerializeField] TMP_Text speed;
        [SerializeField] TMP_Text seat;

        public void Configure(CarCrew newCrew, TMP_Text speedText, TMP_Text seatText)
        {
            crew = newCrew;
            speed = speedText;
            seat = seatText;
        }

        void Update()
        {
            Seat local = crew.LocalSeat;
            speed.text = local == Seat.None ? "" : $"{Mathf.RoundToInt(Mathf.Abs(crew.Car.ForwardSpeed) * 3.6f)} км/ч";
            seat.text = local switch
            {
                Seat.Driver => "Водитель · [I] зажигание · [L]/[K] свет · на стоянке: [E] выйти, [X] пересесть",
                Seat.Navigator => "Штурман · [B] достать из багажника · на стоянке: [E] выйти, [X] пересесть",
                _ => ""
            };
        }
    }
}
