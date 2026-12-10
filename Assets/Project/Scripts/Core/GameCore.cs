using UnityEngine;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace SilentSignal
{
    /// <summary>Anything the player can look at and press E on.</summary>
    public interface IInteractable
    {
        string Prompt { get; }
        void Interact();
    }

    /// <summary>Global event bus. Systems talk through these so nobody has to wait for anybody.</summary>
    public static class GameEvents
    {
        public static event System.Action<ItemId> OnItemCollected;
        public static event System.Action<string> OnPuzzleSolved;
        public static event System.Action OnNetworkRestored;
        public static event System.Action<ObjectiveId> OnObjectiveChanged;
        public static event System.Action<string> OnObjectiveCompleted;
        public static event System.Action<ChapterId> OnChapterStarted;
        public static event System.Action<string> OnToast;
        public static event System.Action<string, float> OnSubtitle;
        public static event System.Action OnContactEstablished;

        public static void ItemCollected(ItemId id) { OnItemCollected?.Invoke(id); }
        public static void PuzzleSolved(string id) { OnPuzzleSolved?.Invoke(id); }
        public static void NetworkRestored() { OnNetworkRestored?.Invoke(); }
        public static void ObjectiveChanged(ObjectiveId id) { OnObjectiveChanged?.Invoke(id); }
        public static void ObjectiveCompleted(string text) { OnObjectiveCompleted?.Invoke(text); }
        public static void ChapterStarted(ChapterId id) { OnChapterStarted?.Invoke(id); }
        public static void Toast(string text) { OnToast?.Invoke(text); }
        public static void Subtitle(string text, float seconds) { OnSubtitle?.Invoke(text, seconds); }
        public static void ContactEstablished() { OnContactEstablished?.Invoke(); }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            OnItemCollected = null; OnPuzzleSolved = null; OnNetworkRestored = null;
            OnObjectiveChanged = null; OnObjectiveCompleted = null; OnChapterStarted = null; OnToast = null;
            OnSubtitle = null; OnContactEstablished = null;
        }
    }

    /// <summary>The island power network (Chapter 6 restores it, Chapter 7 needs the radio relay).</summary>
    public static class NetworkState
    {
        public static bool Lighting, Access, RadioRelay;
        public static bool AllRestored { get { return Lighting && Access && RadioRelay; } }

        public static void RestoreAll()
        {
            Lighting = Access = RadioRelay = true;
            GameEvents.NetworkRestored();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Reset() { Lighting = Access = RadioRelay = false; }
    }

    /// <summary>Scene names follow ChNN_Root (+ _Env, _Logic, _Puzzle layers loaded additively).</summary>
    public static class SceneLoader
    {
        public static string RootName(ChapterId id)
        {
            return id == ChapterId.MainMenu ? "MainMenu" : "Ch" + ((int)id).ToString("00") + "_Root";
        }

        public static void LoadChapter(ChapterId id)
        {
            SceneManager.LoadScene(RootName(id), LoadSceneMode.Single);
        }

        public static void LoadNext(ChapterId current)
        {
            int n = (int)current + 1;
            if (n > (int)ChapterId.CommBase) LoadChapter(ChapterId.MainMenu);
            else LoadChapter((ChapterId)n);
        }
    }

    /// <summary>Creates the persistent managers automatically, so ANY chapter scene can be played directly.</summary>
    public static class GameServices
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            var go = new GameObject("_Game");
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.AddComponent<Inventory>();
            go.AddComponent<ObjectiveManager>();
            go.AddComponent<AudioManager>();
            go.AddComponent<GameHUD>();
            go.AddComponent<DebugKeys>();
        }

        public static void ResetRun()
        {
            Inventory.Clear();
            ObjectiveManager.Set(ObjectiveId.None);
            NetworkState.Reset();
            PuzzleBase.ResetAll();
            GameHUD.ClearFinished();
        }
    }

    /// <summary>Input wrapper: works with the new Input System and the old Input Manager.</summary>
    public static class Inp
    {
        public static bool NotebookPressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.mKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.M);
#endif
        }

        public static Vector2 Move()
        {
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current;
            if (k == null) return Vector2.zero;
            return new Vector2((k.dKey.isPressed ? 1f : 0f) - (k.aKey.isPressed ? 1f : 0f),
                               (k.wKey.isPressed ? 1f : 0f) - (k.sKey.isPressed ? 1f : 0f));
#else
            return new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
#endif
        }

        public static Vector2 Look()
        {
#if ENABLE_INPUT_SYSTEM
            var m = Mouse.current;
            if (m == null) return Vector2.zero;
            return m.delta.ReadValue() * 0.1f;
#else
            return new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y"));
#endif
        }

        public static bool Sprint()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.leftShiftKey.isPressed;
#else
            return Input.GetKey(KeyCode.LeftShift);
#endif
        }

        public static bool InteractPressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.E);
#endif
        }

        public static bool FlashlightPressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.F);
#endif
        }

        public static bool PausePressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.Escape);
#endif
        }

        public static bool ClickPressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
#else
            return Input.GetMouseButtonDown(0);
#endif
        }

        public static bool FKeyPressed(int n)
        {
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current;
            if (k == null) return false;
            switch (n)
            {
                case 1: return k.f1Key.wasPressedThisFrame;
                case 2: return k.f2Key.wasPressedThisFrame;
                case 3: return k.f3Key.wasPressedThisFrame;
                case 4: return k.f4Key.wasPressedThisFrame;
                case 5: return k.f5Key.wasPressedThisFrame;
                case 6: return k.f6Key.wasPressedThisFrame;
                case 7: return k.f7Key.wasPressedThisFrame;
                case 8: return k.f8Key.wasPressedThisFrame;
                case 9: return k.f9Key.wasPressedThisFrame;
            }
            return false;
#else
            return Input.GetKeyDown(KeyCode.F1 + (n - 1));
#endif
        }
    }
}
