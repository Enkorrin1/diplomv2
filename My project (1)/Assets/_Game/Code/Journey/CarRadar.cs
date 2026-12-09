using TMPro;
using UnityEngine;

namespace Game.Journey
{
    /// <summary>Прибор на панели машины: сколько метров и секунд до фронта.</summary>
    public class CarRadar : MonoBehaviour
    {
        [SerializeField] TMP_Text screen;
        [SerializeField] Color calm = new(0.55f, 1f, 0.6f);
        [SerializeField] Color alarm = new(1f, 0.45f, 0.2f);

        public void Configure(TMP_Text newScreen) => screen = newScreen;

        /// <summary>Одна строка об отрыве: для прибора и для экрана.</summary>
        public static string Describe(float gap, Storm storm, string separator)
        {
            if (storm.IsSheltered) return "СТО";
            if (gap <= 0f) return $"В БУРЕ{separator}{-gap:0} м вглубь";

            // Время — сколько осталось, если стоять на месте.
            int seconds = Mathf.CeilToInt(gap / storm.Config.speed);
            return $"БУРЯ {gap:0} м{separator}{seconds / 60}:{seconds % 60:00}";
        }

        void Update()
        {
            var storm = Storm.Current;
            if (storm == null || !storm.IsSpawned)
            {
                screen.text = "";
                return;
            }

            float gap = storm.CarGap;
            screen.text = Describe(gap, storm, "\n");
            bool near = gap < storm.Config.nearAt && storm.Phase == RunPhase.Running;
            screen.color = near ? alarm : calm;
            // Вблизи фронта прибор сбоит.
            screen.enabled = !near || Mathf.PerlinNoise(Time.time * 9f, 7f) > 0.3f;
        }
    }
}
