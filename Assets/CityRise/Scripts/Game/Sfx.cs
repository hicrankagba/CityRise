using System;
using System.Collections;
using System.Collections.Generic;
using CityRise.Progression;
using UnityEngine;

namespace CityRise.Game
{
    /// <summary>
    /// Ses efektleri ve sakin fon müziği. Sesler dosyadan değil koddan üretilir (lisans gerekmez);
    /// ileride gerçek ses dosyaları gelirse yalnızca Make/BuildMusic değişir.
    /// Açık/kapalı tercihleri cihazda saklanır.
    /// </summary>
    public class Sfx : MonoBehaviour
    {
        public enum Sound { Click, Coin, Sale, Build, Upgrade, LevelUp, Mission, Truck, Ready, Warning }

        const int Rate = 22050;
        static Sfx instance;

        readonly Dictionary<Sound, AudioClip> clips = new Dictionary<Sound, AudioClip>();
        readonly Dictionary<Sound, float> lastPlayed = new Dictionary<Sound, float>();
        AudioSource effects, music;

        public static bool SoundOn
        {
            get => PlayerPrefs.GetInt("cityrise.ses", 1) == 1;
            set { PlayerPrefs.SetInt("cityrise.ses", value ? 1 : 0); PlayerPrefs.Save(); }
        }

        public static bool MusicOn
        {
            get => PlayerPrefs.GetInt("cityrise.muzik", 1) == 1;
            set
            {
                PlayerPrefs.SetInt("cityrise.muzik", value ? 1 : 0);
                PlayerPrefs.Save();
                if (instance != null) instance.ApplyMusic();
            }
        }

        public static void Play(Sound sound)
        {
            if (instance != null) instance.PlayInternal(sound);
        }

        public void Init(GameManager game)
        {
            instance = this;
            // Sahnede ses dinleyicisi yoksa hiçbir ses duyulmaz.
            if (FindAnyObjectByType<AudioListener>() == null)
            {
                var cam = game.ActiveCamera;
                (cam != null ? cam.gameObject : gameObject).AddComponent<AudioListener>();
            }
            effects = gameObject.AddComponent<AudioSource>();
            effects.playOnAwake = false;
            effects.volume = 0.55f;
            music = gameObject.AddComponent<AudioSource>();
            music.playOnAwake = false;
            music.loop = true;
            music.volume = 0.16f;

            foreach (Sound s in Enum.GetValues(typeof(Sound))) clips[s] = Make(s);

            var eco = game.Economy;
            eco.Collected += (plot, amount, xp) => PlayInternal(Sound.Coin);
            eco.BusinessBuilt += (plot, b) => PlayInternal(Sound.Build);
            eco.BusinessAcquired += (plot, b) => PlayInternal(Sound.Build);
            eco.BusinessUpgraded += (plot, b) => PlayInternal(Sound.Upgrade);
            eco.LeveledUp += (level, unlocked) => PlayInternal(Sound.LevelUp);
            eco.SoldOut += b => PlayInternal(Sound.Warning);
            eco.ProductionReady += (b, slot) => { if (!b.Managed) PlayInternal(Sound.Ready); };
            eco.DeliveryArrived += (b, p, n) => { if (!b.Managed) PlayInternal(Sound.Truck); };
            // Satış sesi yalnızca oyuncunun içinde olduğu dükkanda.
            eco.Sold += (b, p, price) => { if (game.InInterior && game.InteriorPlotId == b.plotId) PlayInternal(Sound.Sale); };
            game.Missions.Completed += d => PlayInternal(Sound.Mission);
            game.Missions.Claimed += d => PlayInternal(Sound.Coin);
            StartCoroutine(BuildMusic());
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
            foreach (var c in clips.Values) if (c != null) Destroy(c);
            if (music != null && music.clip != null) Destroy(music.clip);
        }

        void PlayInternal(Sound s)
        {
            if (!SoundOn || effects == null || !clips.TryGetValue(s, out var clip)) return;
            // Aynı ses üst üste binmesin.
            if (lastPlayed.TryGetValue(s, out float t) && Time.unscaledTime - t < 0.08f) return;
            lastPlayed[s] = Time.unscaledTime;
            effects.PlayOneShot(clip);
        }

        void ApplyMusic()
        {
            if (music == null || music.clip == null) return;
            if (MusicOn && !music.isPlaying) music.Play();
            else if (!MusicOn) music.Stop();
        }

        // ------------------------------------------------------------ Üretim

        static AudioClip Make(Sound s)
        {
            switch (s)
            {
                case Sound.Click: return Clip(s, 0.07f, (0f, 660f, 0.06f, 0.35f));
                case Sound.Coin: return Clip(s, 0.45f, (0f, 988f, 0.12f, 0.45f), (0.07f, 1319f, 0.36f, 0.5f));
                case Sound.Sale: return Clip(s, 0.22f, (0f, 1175f, 0.2f, 0.25f));
                case Sound.Build: return Clip(s, 0.75f, (0f, 131f, 0.2f, 0.7f), (0.14f, 165f, 0.2f, 0.6f), (0.28f, 262f, 0.45f, 0.5f), (0.28f, 392f, 0.45f, 0.35f));
                case Sound.Upgrade: return Clip(s, 0.6f, (0f, 523f, 0.18f, 0.4f), (0.09f, 659f, 0.18f, 0.4f), (0.18f, 784f, 0.4f, 0.45f));
                case Sound.LevelUp: return Clip(s, 1.2f, (0f, 523f, 0.25f, 0.4f), (0.13f, 659f, 0.25f, 0.4f), (0.26f, 784f, 0.25f, 0.4f), (0.39f, 1047f, 0.8f, 0.45f), (0.39f, 659f, 0.8f, 0.25f));
                case Sound.Mission: return Clip(s, 0.6f, (0f, 784f, 0.2f, 0.4f), (0.13f, 1047f, 0.45f, 0.4f));
                case Sound.Truck: return Clip(s, 0.5f, (0f, 370f, 0.17f, 0.4f), (0f, 466f, 0.17f, 0.3f), (0.23f, 370f, 0.25f, 0.4f), (0.23f, 466f, 0.25f, 0.3f));
                case Sound.Ready: return Clip(s, 0.9f, (0f, 1568f, 0.85f, 0.4f));
                default: return Clip(s, 0.45f, (0f, 330f, 0.2f, 0.4f), (0.16f, 247f, 0.28f, 0.45f));
            }
        }

        static AudioClip Clip(Sound s, float seconds, params (float at, float freq, float length, float volume)[] notes)
        {
            var data = new float[Mathf.CeilToInt(seconds * Rate)];
            foreach (var n in notes) AddNote(data, n.at, n.freq, n.length, n.volume, false);
            var clip = AudioClip.Create("ses_" + s, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Çan benzeri kısa nota. wrap: sona taşan kısım başa eklenir (müzik döngüsü kesintisiz olsun).</summary>
        static void AddNote(float[] data, float at, float freq, float length, float volume, bool wrap)
        {
            int start = (int)(at * Rate), count = (int)(length * Rate);
            for (int i = 0; i < count; i++)
            {
                int k = start + i;
                if (k >= data.Length)
                {
                    if (!wrap) break;
                    k %= data.Length;
                }
                float t = i / (float)Rate;
                float envelope = Mathf.Min(1f, t / 0.005f) * Mathf.Exp(-4f * t / length) * Mathf.Clamp01((length - t) / 0.02f);
                float phase = 2f * Mathf.PI * freq * t;
                data[k] += (Mathf.Sin(phase) + 0.25f * Mathf.Sin(phase * 2f) + 0.1f * Mathf.Sin(phase * 3f)) * envelope * volume * 0.7f;
            }
        }

        /// <summary>32 saniyelik sakin döngü: yavaş akorlar üstünde seyrek pentatonik ezgi. Oyunu dondurmamak için karelere bölünür.</summary>
        IEnumerator BuildMusic()
        {
            const float beat = 0.5f;
            var data = new float[(int)(64 * beat * Rate)];
            // Do - La minör - Fa - Sol (her biri 8 vuruş, iki tur).
            int[][] chords = { new[] { 48, 55, 64 }, new[] { 45, 52, 60 }, new[] { 41, 53, 57 }, new[] { 43, 55, 59 } };
            int[] scale = { 72, 74, 76, 79, 81, 84 };
            var rng = new System.Random(7);
            int step = 2;
            for (int b = 0; b < 64; b++)
            {
                var chord = chords[b / 8 % 4];
                if (b % 8 == 0) foreach (int note in chord) AddNote(data, b * beat, Freq(note), 4f, 0.22f, true);
                else if (b % 2 == 0) AddNote(data, b * beat, Freq(chord[b / 2 % 3] + 12), 1.4f, 0.14f, true);
                if (rng.NextDouble() < 0.5)
                {
                    step = Mathf.Clamp(step + rng.Next(-2, 3), 0, scale.Length - 1);
                    AddNote(data, b * beat, Freq(scale[step]), 1.2f, 0.2f, true);
                }
                if (b % 4 == 3) yield return null;
            }
            var clip = AudioClip.Create("fon_muzigi", data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            music.clip = clip;
            ApplyMusic();
        }

        static float Freq(int midi) => 440f * Mathf.Pow(2f, (midi - 69) / 12f);
    }
}
