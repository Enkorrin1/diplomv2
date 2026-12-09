using UnityEngine;

namespace Game.Journey
{
    /// <summary>Буря участка: скорость, ступени тревоги, урон и реплики «Маяка».</summary>
    [CreateAssetMenu(menuName = "Game/Storm Config")]
    public class StormConfig : ScriptableObject
    {
        [Header("Движение")]
        public float speed = 13.5f;
        [Tooltip("Отрыв в момент выезда, м.")]
        public float startGap = 900f;
        [Tooltip("Сколько метров должна проехать машина, чтобы выезд начался.")]
        public float startAfter = 5f;
        [Tooltip("За сколько метров до конца трассы участок считается пройденным.")]
        public float finishMargin = 8f;

        [Header("Ступени тревоги, м")]
        public float hearAt = 700f;
        public float closeAt = 400f;
        public float nearAt = 180f;

        [Header("Внутри бури")]
        [Tooltip("Глубина полной силы, м за фронтом.")]
        public float fullDepth = 150f;
        [Tooltip("Сила у самого фронта.")]
        [Range(0f, 1f)] public float edgeStrength = 0.25f;
        public float healthOnFoot = 4f;
        public float healthInCar = 0.8f;
        public float frameWear = 0.01f;
        public float lampWear = 0.008f;
        public float tyreWear = 0.003f;
        [Tooltip("Боковые порывы ветра, м/с².")]
        public float windPush = 2.5f;
        [Tooltip("Раскачивание кузова, рад/с².")]
        public float windRock = 1.2f;

        [Header("«Маяк»")]
        public string lineStart = "«Маяк»: вышли. Фронт у тебя за спиной, не задерживайся.";
        public string lineHear = "«Маяк»: фронт в семистах метрах. Птицы уже молчат.";
        public string lineClose = "«Маяк»: четыреста метров. Темнеет, связь трещит.";
        public string lineNear = "«Маяк»: он у тебя на хвосте! Бросай всё и жми!";
        public string lineInside = "…ш-ш-ш… Мая… не слыш… ш-ш…";
        public string lineOutside = "«Маяк»: слышу тебя снова. Не останавливайся.";
        public string lineArrived = "«Маяк»: ты под крышей. Выдохни.";
    }
}
