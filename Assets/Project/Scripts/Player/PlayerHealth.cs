using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SilentSignal
{
    /// <summary>The survivor's health: 100, slow regeneration after a quiet spell, death at 0. No health bar: the
    /// state shows only through the screen (<see cref="InjuryFeedback"/>).
    ///
    /// Installs the survival layer (health, fall damage, injury feedback, checkpoints) on the player at runtime,
    /// like the other player layers, so no scene or prefab edits.</summary>
    [DefaultExecutionOrder(-50)]
    public class PlayerHealth : MonoBehaviour
    {
        public static PlayerHealth Active { get; private set; }

        public float Max => Settings.maxHealth;
        public float Current { get; private set; }
        public float Fraction => Max > 0f ? Current / Max : 0f;
        public bool Dead { get; private set; }
        public string DeathCause { get; private set; } = "";
        /// <summary>Seconds since the last damage.</summary>
        public float SinceDamage { get; private set; } = 999f;

        /// <summary>amount, health after.</summary>
        public event Action<float, float> Damaged;
        public event Action<string> Died;
        public event Action Revived;

        static PlayerSurvivalSettings Settings => PlayerSurvivalSettings.Instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

#if UNITY_EDITOR
        // A script reload during play drops static subscriptions: hook again (and cover the loaded player).
        [UnityEditor.InitializeOnLoadMethod]
        static void AfterEditorReload() { if (Application.isPlaying) { Hook(); Install(); } }
#endif

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Install();

        static void Install()
        {
            // Inactive too: the player can still be switched off while its scene finishes loading.
            foreach (FirstPersonController c in FindObjectsByType<FirstPersonController>(FindObjectsInactive.Include))
            {
                GameObject go = c.gameObject;
                if (go.GetComponent<PlayerHealth>() == null) go.AddComponent<PlayerHealth>();
                if (go.GetComponent<FallDamage>() == null) go.AddComponent<FallDamage>();
                if (go.GetComponent<InjuryFeedback>() == null) go.AddComponent<InjuryFeedback>();
                if (go.GetComponent<FallAudio>() == null) go.AddComponent<FallAudio>();
                if (go.GetComponent<PlayerCheckpoints>() == null) go.AddComponent<PlayerCheckpoints>();
            }
        }

        void Awake() { Current = Max; }
        void OnEnable() { Active = this; }
        void OnDisable() { if (Active == this) Active = null; }

        public void Damage(float amount, string cause)
        {
            if (Dead || amount <= 0f) return;
            Current = Mathf.Max(0f, Current - amount);
            SinceDamage = 0f;
            Damaged?.Invoke(amount, Current);
            if (Current <= 0f) Kill(cause);
        }

        public void Heal(float amount)
        {
            if (!Dead) Current = Mathf.Min(Max, Current + amount);
        }

        public void Kill(string cause)
        {
            if (Dead) return;
            Current = 0f;
            Dead = true;
            DeathCause = cause;
            Died?.Invoke(cause);
        }

        public void Revive()
        {
            Dead = false;
            DeathCause = "";
            Current = Max;
            SinceDamage = 999f;
            Revived?.Invoke();
        }

        void Update()
        {
            if (Dead) return;
            SinceDamage += Time.deltaTime;
            if (SinceDamage >= Settings.regenDelay && Current < Max)
                Current = Mathf.Min(Max, Current + Settings.regenPerSecond * Time.deltaTime);
        }
    }
}
