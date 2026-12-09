using UnityEngine;

namespace Game.Journey
{
    /// <summary>«Маяк»: говорит только по делу, по смене положения бури. Пока без голоса.</summary>
    public class Radio : MonoBehaviour
    {
        [SerializeField] float showTime = 6f;

        Alarm worst;
        Alarm last;
        RunPhase phase;
        float until;
        string line = "";

        /// <summary>Что сейчас звучит из рации, или пусто.</summary>
        public string Line => Time.time < until ? line : "";

        /// <summary>Сколько раз рация включалась: по этому щёлкают помехи.</summary>
        public int Spoken { get; private set; }

        void Update()
        {
            var storm = Storm.Current;
            if (storm == null || !storm.IsSpawned)
            {
                worst = last = Alarm.Far;
                phase = RunPhase.Waiting;
                until = 0f;
                return;
            }

            var config = storm.Config;
            var now = storm.Phase;
            if (now != phase)
            {
                phase = now;
                if (now == RunPhase.Waiting) worst = last = Alarm.Far;
                if (now == RunPhase.Running) Say(config.lineStart);
                else if (now == RunPhase.Arrived) Say(config.lineArrived);
            }
            if (now != RunPhase.Running) return;

            var stage = StormRules.Stage(storm.CarGap, config);
            if (stage == last) return;

            if (stage == Alarm.Inside) Say(config.lineInside);
            else if (last == Alarm.Inside) Say(config.lineOutside);
            // Каждую ступень объявляют один раз за выезд.
            else if (stage > worst) Say(stage == Alarm.Heard ? config.lineHear
                : stage == Alarm.Close ? config.lineClose : config.lineNear);

            last = stage;
            if (stage > worst) worst = stage;
        }

        void Say(string text)
        {
            line = text;
            until = Time.time + showTime;
            Spoken++;
        }
    }
}
