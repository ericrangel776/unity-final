using System.Collections.Generic;
using DeckArpg.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DeckArpg.UI
{
    /// <summary>
    /// Owns the M3 run screens (docs/specs/m3-ui.md): shows at most one <see cref="RunScreen"/>, routes the menu keys
    /// to it, and is the <b>only writer</b> of <see cref="PlayerCombatInput.InputBlocked"/>.
    /// The block turns on as soon as a screen shows, but turns off only in <c>LateUpdate</c>: the number keys are
    /// also the card slots, so a `1` that closes a screen must not be read as a card play later in the same frame.
    /// </summary>
    public sealed class RunScreens : MonoBehaviour
    {
        /// <summary>Above every combat HUD canvas (the highest, DeadlockView, is 11), so nothing draws over a screen.</summary>
        public const int SortingOrder = 30;

        [Tooltip("Found in the scene if empty.")]
        [SerializeField] private RunDirector director;

        private readonly List<RunScreen> attached = new List<RunScreen>();
        private readonly Dictionary<RunScreen, RectTransform> roots = new Dictionary<RunScreen, RectTransform>();
        private readonly List<CanvasGroup> hiddenHud = new List<CanvasGroup>();
        private Canvas canvas;
        private RectTransform dim;
        private UnityEngine.UI.Image dimImage;
        private int lastHiddenFrame = -1;

        public RunDirector Director => director;
        public RunScreen Current { get; private set; }
        public Canvas Canvas => canvas;
        public bool InputBlocked => director != null && director.Player != null && director.Player.InputBlocked;
        /// <summary>True while the combat HUD (every overlay canvas sorted below the screens) is hidden behind an open screen.</summary>
        public bool CombatHudHidden => hiddenHud.Count > 0;

        private void Awake()
        {
            if (director == null) director = FindAnyObjectByType<RunDirector>();
            UiFactory.EnsureEventSystem();
            canvas = UiFactory.CreateOverlayCanvas(transform, "RunScreensCanvas", SortingOrder);
            // Without a raycaster the EventSystem never hits the screen's buttons, so mouse clicks do nothing.
            canvas.gameObject.AddComponent<UnityEngine.UI.GraphicRaycaster>();
            // Dims the arena behind an open screen and catches clicks that miss a button.
            dimImage = UiFactory.CreateImage(canvas.transform, "Dim", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, UiPalette.WithAlpha(UiPalette.Felt, UiPalette.DimAlpha));
            dimImage.raycastTarget = true;
            dim = dimImage.rectTransform;
            Stretch(dim);
            dim.gameObject.SetActive(false);

            foreach (var screen in GetComponents<RunScreen>()) Attach(screen);
            if (director != null) director.StateChanged += HandleStateChanged;
        }

        private void OnDestroy()
        {
            if (director != null) director.StateChanged -= HandleStateChanged;
        }

        private void HandleStateChanged(RunDirectorState state)
        {
            if (Current != null && !Current.ValidIn(state)) Hide();
        }

        /// <summary>Registers a screen added after Awake (tests). Screens on this GameObject are attached automatically.</summary>
        public void Attach(RunScreen screen)
        {
            if (screen == null || attached.Contains(screen)) return;
            var root = UiFactory.CreateRect(canvas.transform, screen.GetType().Name, new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Stretch(root);
            screen.Attach(this, root);
            root.gameObject.SetActive(false);
            attached.Add(screen);
            roots[screen] = root;
        }

        /// <summary>The <typeparamref name="T"/> screen on this object, added and attached the first time it's asked for.</summary>
        public T Get<T>() where T : RunScreen
        {
            var screen = GetComponent<T>();
            if (screen == null) screen = gameObject.AddComponent<T>();
            Attach(screen);
            return screen;
        }

        /// <summary>Shows <paramref name="screen"/> (closing any other) and blocks player input right away.</summary>
        public void Show(RunScreen screen)
        {
            if (screen == null) return;
            Attach(screen);
            if (Current != null && Current != screen) roots[Current].gameObject.SetActive(false);
            Current = screen;
            dimImage.color = UiPalette.WithAlpha(UiPalette.Felt, screen.DimAlpha);
            dim.gameObject.SetActive(true);
            roots[screen].gameObject.SetActive(true);
            SetBlocked(true);
            HideCombatHud();
            screen.Opened();
            screen.Refresh();
            DealIn(screen, screen.DealInItems());
        }

        /// <summary>The deal-in driver on <paramref name="screen"/>'s root (added the first time it's asked for).</summary>
        public UiDealIn DealInFor(RunScreen screen)
        {
            Attach(screen);
            var root = roots[screen];
            var dealIn = root.GetComponent<UiDealIn>();
            return dealIn != null ? dealIn : root.gameObject.AddComponent<UiDealIn>();
        }

        /// <summary>Deals <paramref name="items"/> in on <paramref name="screen"/> (finishes at once with motion off).</summary>
        public void DealIn(RunScreen screen, IReadOnlyList<RectTransform> items)
        {
            if (screen == null || items == null || items.Count == 0) return;
            DealInFor(screen).Play(items);
        }

        /// <summary>
        /// Snaps the open screen's deal-in to its end. Called before any key or click is routed, so input is never
        /// locked behind motion: the key then does what it always did.
        /// </summary>
        public void FinishMotion()
        {
            if (Current == null) return;
            var dealIn = roots[Current].GetComponent<UiDealIn>();
            if (dealIn != null && dealIn.IsPlaying) dealIn.Finish();
        }

        /// <summary>Closes the open screen. Player input is released at the end of this frame (see class summary).</summary>
        public void Hide()
        {
            if (Current == null) return;
            roots[Current].gameObject.SetActive(false);
            dim.gameObject.SetActive(false);
            Current = null;
            lastHiddenFrame = Time.frameCount;
            ShowCombatHud();
        }

        /// <summary>Routes a number key: <paramref name="index"/> 0 = key `1`.</summary>
        public void HandleKey(int index) { if (Current == null) return; FinishMotion(); Current.Select(index); }

        /// <summary>
        /// Esc with no screen open: opens the pause menu if <see cref="PauseView.CanOpen"/> allows it and no screen
        /// closed earlier this frame (that Esc was the screen's own). Returns whether it paused.
        /// </summary>
        public bool TryPause()
        {
            if (Current != null || Time.frameCount == lastHiddenFrame || !PauseView.CanOpen(director)) return false;
            PauseView.Open(this);
            return true;
        }
        public void HandleBack() { if (Current == null) return; FinishMotion(); Current.Back(); }
        public void HandleConfirm() { if (Current == null) return; FinishMotion(); Current.Confirm(); }
        /// <summary>Routes W/S or Up/Down: -1 = up.</summary>
        public void HandleNavigate(int delta) { if (Current == null) return; FinishMotion(); Current.Navigate(delta); }
        /// <summary>Routes A/D or Left/Right: -1 = left.</summary>
        public void HandleAdjust(int delta) { if (Current == null) return; FinishMotion(); Current.Adjust(delta); }

        private void Update()
        {
            // A click finishes the deal-in on the press, before the button's click (on release) is handled.
            var mouse = Mouse.current;
            if (Current != null && mouse != null && mouse.leftButton.wasPressedThisFrame) FinishMotion();
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (Current == null)
            {
                // Esc in play pauses (docs/specs/m5.7-front-end.md), but not with the Esc that just closed a screen.
                if (keyboard.escapeKey.wasPressedThisFrame) TryPause();
                return;
            }
            // `1`-`9` (top row or numpad). Key.Digit1..Digit9 and Key.Numpad1..Numpad9 are contiguous in the enum.
            for (int i = 0; i < 9; i++)
            {
                if (!keyboard[Key.Digit1 + i].wasPressedThisFrame && !keyboard[Key.Numpad1 + i].wasPressedThisFrame) continue;
                HandleKey(i);
                return;
            }
            if (keyboard.escapeKey.wasPressedThisFrame) HandleBack();
            else if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame
                     || keyboard.spaceKey.wasPressedThisFrame) HandleConfirm();
            else if (keyboard.wKey.wasPressedThisFrame || keyboard.upArrowKey.wasPressedThisFrame) HandleNavigate(-1);
            else if (keyboard.sKey.wasPressedThisFrame || keyboard.downArrowKey.wasPressedThisFrame) HandleNavigate(+1);
            else if (keyboard.aKey.wasPressedThisFrame || keyboard.leftArrowKey.wasPressedThisFrame) HandleAdjust(-1);
            else if (keyboard.dKey.wasPressedThisFrame || keyboard.rightArrowKey.wasPressedThisFrame) HandleAdjust(+1);
        }

        private void LateUpdate()
        {
            // Release only after every Update this frame has run (see class summary).
            if (Current == null && InputBlocked) SetBlocked(false);
        }

        private void OnDisable()
        {
            if (director != null && director.Player != null) director.Player.InputBlocked = false;
            ShowCombatHud();
        }

        private void SetBlocked(bool blocked)
        {
            if (director != null && director.Player != null) director.Player.InputBlocked = blocked;
        }

        /// <summary>
        /// Hides the combat HUD (hand, stock, reload bar, prompts) so it can't clutter or overlap a screen
        /// (docs/specs/m3-blue-polish.md). Uses a CanvasGroup, which no HUD view touches, so their own toggles keep working.
        /// The HUD strip sorts above the screens and stays visible.
        /// </summary>
        private void HideCombatHud()
        {
            if (CombatHudHidden) return;
            foreach (var hud in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                // Screen-space only (overlay, or camera space in the screenshot capture); world-space telegraphs stay.
                if (!hud.isRootCanvas || hud.renderMode == RenderMode.WorldSpace) continue;
                if (hud == canvas || hud.sortingOrder >= SortingOrder) continue;
                var group = hud.GetComponent<CanvasGroup>();
                if (group == null) group = hud.gameObject.AddComponent<CanvasGroup>();
                group.alpha = 0f;
                group.blocksRaycasts = false;
                hiddenHud.Add(group);
            }
        }

        private void ShowCombatHud()
        {
            foreach (var group in hiddenHud)
            {
                if (group == null) continue;
                group.alpha = 1f;
                group.blocksRaycasts = true;
            }
            hiddenHud.Clear();
        }

        internal static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = Vector2.zero;
        }
    }
}
