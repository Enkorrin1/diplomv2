using System;
using System.IO;
using Game.Vehicle;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>
    /// Разово создаёт черновой зацикленный звук мотора и ставит его на префаб машины.
    /// Готовый файл и уже настроенный префаб не перезаписывает.
    /// </summary>
    public static class EngineAudioInstaller
    {
        const string CarPath = "Assets/_Game/Prefabs/Car.prefab";
        const string ConfigPath = "Assets/_Game/Data/CarConfig.asset";
        const string ClipPath = "Assets/_Game/Audio/EngineLoop.wav";

        [MenuItem("Game/Поставить звук мотора на машину")]
        public static void Install()
        {
            if (!File.Exists(ClipPath))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ClipPath));
                File.WriteAllBytes(ClipPath, BuildWav());
                AssetDatabase.ImportAsset(ClipPath);
            }

            var car = PrefabUtility.LoadPrefabContents(CarPath);
            try
            {
                if (car.GetComponent<EngineAudio>() != null)
                {
                    Debug.LogWarning("Звук мотора уже установлен.");
                    return;
                }

                var source = car.AddComponent<AudioSource>();
                source.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(ClipPath);
                source.loop = true;
                source.playOnAwake = true;
                source.spatialBlend = 0.6f;
                source.dopplerLevel = 0f;
                car.AddComponent<EngineAudio>().Configure(AssetDatabase.LoadAssetAtPath<VehicleConfig>(ConfigPath));
                PrefabUtility.SaveAsPrefabAsset(car, CarPath);
                Debug.Log("Звук мотора установлен.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(car);
            }
        }

        // Одна секунда, все частоты целые — стык петли не слышен.
        static byte[] BuildWav()
        {
            const int rate = 44100;
            var random = new System.Random(7);
            var noise = new float[rate / 50];
            for (int i = 0; i < noise.Length; i++) noise[i] = (float)random.NextDouble() * 2f - 1f;

            var samples = new float[rate];
            float peak = 0f;
            for (int i = 0; i < rate; i++)
            {
                double t = (double)i / rate;
                double value = 0;
                // Гармоники вспышек в цилиндрах и неровность холостого хода.
                for (int h = 1; h <= 8; h++) value += Math.Sin(2 * Math.PI * 50 * h * t + h * 1.7) / h;
                value += 0.5 * Math.Sin(2 * Math.PI * 25 * t) + 0.25 * Math.Sin(2 * Math.PI * 75 * t);
                value *= 1 + 0.25 * Math.Sin(2 * Math.PI * 12 * t);
                value += noise[i % noise.Length] * 0.12;
                samples[i] = (float)value;
                peak = Mathf.Max(peak, Mathf.Abs(samples[i]));
            }

            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream);
            writer.Write("RIFF".ToCharArray());
            writer.Write(36 + rate * 2);
            writer.Write("WAVEfmt ".ToCharArray());
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)1);
            writer.Write(rate);
            writer.Write(rate * 2);
            writer.Write((short)2);
            writer.Write((short)16);
            writer.Write("data".ToCharArray());
            writer.Write(rate * 2);
            foreach (float sample in samples) writer.Write((short)(sample / peak * 0.8f * short.MaxValue));
            writer.Flush();
            return stream.ToArray();
        }
    }
}
