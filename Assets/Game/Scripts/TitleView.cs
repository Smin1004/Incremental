using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Incremental
{
    /// <summary>
    /// 30 §4 (17th pass): the title screen, first thing at launch and where the Esc menu's "to the title" goes. No art:
    /// the backdrop, the dust turning slowly round the middle, and the save's highest body (a protostar-like brown dwarf
    /// without a save). Placeholder title (D7), menu continue (with a save) / new game (confirm box over a save) / options
    /// / quit. Entering takes UITheme.title.enterSec: the dust falls into the middle and the light rises (× effect
    /// intensity), with the rising sound, then the next screen comes up under a fading veil. Three layouts from the stage
    /// 1 drafts (UITheme.title.layout); the debug key Y cycles them. Time on this screen is not on the play clock (30 §8).
    /// </summary>
    public sealed class TitleView : MonoBehaviour
    {
        GameRoot root;
        Canvas canvas, veilCanvas;
        RectTransform rect;
        TMP_Text title, sub;
        PlanetIcon body;
        UIButton[] buttons;
        CanvasGroup group;
        Image veil;
        OptionsPanel options;
        ConfirmBox confirm;
        readonly DustForce[] forces = new DustForce[1];
        float enterAge = -1f, fadeAge = -1f, veilFrom;
        Action enterAction;
        bool hasSave;
        int layout;

        public bool IsOpen { get; private set; }
        /// <summary>The dust is drawn behind the title (GameRoot hides it on the result and tree screens).</summary>
        public bool ShowsDust => IsOpen;
        public bool Entering => enterAge >= 0f;

        UITitleStyle T => root.Ui.Theme.title;

        public void Init(GameRoot gameRoot)
        {
            root = gameRoot;
            var ui = root.Ui;
            var th = ui.Theme;
            canvas = UIBuilder.CreateCanvas("Title", transform);
            canvas.sortingOrder = 80;
            rect = (RectTransform)canvas.transform;
            group = canvas.gameObject.AddComponent<CanvasGroup>();
            body = PlanetIcon.Create("Body", rect, root.planetMaterial);
            title = UIBuilder.CreateText("Name", rect, ui.FontBold, 100f, TextAnchor.MiddleCenter, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(1600f, 180f));
            title.text = UIStrings.TitleName;
            sub = UIBuilder.CreateText("Sub", rect, ui.Font, th.sizeBody, TextAnchor.MiddleCenter, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(1000f, 40f));
            string[] labels = { UIStrings.MenuContinue, UIStrings.MenuNewGame, UIStrings.MenuOptions, UIStrings.MenuQuit };
            Action[] actions = { Continue, NewGame, () => options.Open(), Quit };
            buttons = new UIButton[labels.Length];
            for (int i = 0; i < labels.Length; i++)
                buttons[i] = UIButton.Create(root, "Menu" + i, rect, labels[i], null, Vector2.zero, Vector2.zero, Vector2.zero, T.menuButtonSize, actions[i]);
            options = new OptionsPanel(root, rect);
            confirm = new ConfirmBox(root, rect, UIStrings.ConfirmNewGame, UIStrings.ConfirmYes, UIStrings.ConfirmNo);

            veilCanvas = UIBuilder.CreateCanvas("TitleVeil", transform);
            veilCanvas.sortingOrder = 95;
            veil = UIBuilder.CreateImage("Veil", veilCanvas.transform, Color.clear, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            veil.rectTransform.anchorMin = Vector2.zero;
            veil.rectTransform.anchorMax = Vector2.one;
            veil.raycastTarget = false;
            veilCanvas.gameObject.SetActive(false);
            canvas.gameObject.SetActive(false);
            layout = T.layout;
        }

        /// <summary>Opens the title over whatever is behind it: the other screens are hidden, the dust is laid out again.</summary>
        public void Show(bool saveExists)
        {
            hasSave = saveExists;
            IsOpen = true;
            enterAge = -1f;
            group.interactable = true;
            root.Result.Hide();
            root.Tree.Hide();
            if (root.Solar != null) root.Solar.Hide();
            root.Hud.CanvasRect.gameObject.SetActive(false);
            canvas.gameObject.SetActive(true);
            buttons[0].gameObject.SetActive(hasSave);
            // 31 §2: the booth demo has one button, 체험 시작 (a new game in memory; options and quit are operator keys).
            if (Demo.Active)
            {
                buttons[0].gameObject.SetActive(false);
                buttons[1].SetLabel(UIStrings.DemoStart);
                buttons[2].gameObject.SetActive(false);
                buttons[3].gameObject.SetActive(false);
            }
            // A save without a body yet shows the same as no save.
            bool made = hasSave && root.HighestTierEver > 0;
            var tier = root.celestialTable.Get(made ? root.HighestTierEver : T.noSaveTier) ?? root.celestialTable.Get(1);
            sub.text = made ? string.Format(UIStrings.TitleBest, UIStrings.TierName(tier.tier)) : UIStrings.TitleNoSave;
            bodyTier = tier;
            Layout();
            var s = TitleStats();
            root.Dust.Reset(T.dustCount, root.CameraArea(), Center(), s);
            Debug.Log("[Title] open" + (hasSave ? $": save of run {root.Meta.runCount}, best body tier {tier.tier}" : ": no save") +
                      $", layout {"ABC"[Mathf.Clamp(layout, 0, 2)]}");
        }

        CelestialTier bodyTier;

        /// <summary>Puts the title, the body and the menu where the layout says (A centered, B left column, C overlap).</summary>
        void Layout()
        {
            var t = T;
            int l = Mathf.Clamp(layout, 0, 2);
            var d = root.Ui.Direction;
            title.fontSize = Pick(t.titleSize, l, 100f);
            title.characterSpacing = Pick(t.titleSpacing, l, 14f);
            title.color = t.titleColor;
            sub.color = t.subColor;
            float bodyPx = Pick(t.bodyPx, l, 300f);
            var c = new Vector2(0.5f, 0.5f);
            Vector2 bodyAnchor, bodyPos, titleAnchor, titlePos, subPos;
            TextAlignmentOptions align = TextAlignmentOptions.Center;
            if (l == 1)
            {
                bodyAnchor = new Vector2(0.68f, 0.5f); bodyPos = Vector2.zero;
                titleAnchor = new Vector2(0f, 0.5f); titlePos = new Vector2(150f, 230f); subPos = new Vector2(156f, 150f);
                align = TextAlignmentOptions.Left;
            }
            else if (l == 2)
            {
                bodyAnchor = c; bodyPos = new Vector2(0f, 60f);
                titleAnchor = c; titlePos = new Vector2(0f, 60f); subPos = new Vector2(0f, -120f);
            }
            else
            {
                bodyAnchor = c; bodyPos = new Vector2(0f, 40f);
                titleAnchor = new Vector2(0.5f, 1f); titlePos = new Vector2(0f, -190f); subPos = new Vector2(0f, -290f);
            }
            Place(body.rectTransform, bodyAnchor, c, bodyPos, new Vector2(bodyPx * 1.2f, bodyPx * 1.2f));
            body.Set(bodyTier.look, 0.37f, 18.0, new Vector2(-0.6f, 0.5f), bodyPx);
            Vector2 pivot = l == 1 ? new Vector2(0f, 0.5f) : c;
            Place(title.rectTransform, titleAnchor, pivot, titlePos, new Vector2(1600f, title.fontSize * 1.4f));
            Place(sub.rectTransform, titleAnchor, pivot, subPos, new Vector2(1000f, 40f));
            title.alignment = align;
            sub.alignment = align;

            // The visible buttons, in order.
            int n = 0;
            foreach (var b in buttons) if (b.gameObject.activeSelf) n++;
            var size = t.menuButtonSize;
            int k = 0;
            foreach (var b in buttons)
            {
                if (!b.gameObject.activeSelf) continue;
                var rt = (RectTransform)b.transform;
                if (l == 2)
                {
                    float w = t.rowButtonWidth, total = n * w + (n - 1) * t.menuGapPx * 2f;
                    Place(rt, new Vector2(0.5f, 0f), new Vector2(0f, 0f), new Vector2(-total * 0.5f + k * (w + t.menuGapPx * 2f), 110f), new Vector2(w, size.y));
                }
                else if (l == 1)
                    Place(rt, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(150f, 40f - k * (size.y + t.menuGapPx)), size);
                else
                    Place(rt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 330f - k * (size.y + t.menuGapPx)), size);
                k++;
            }
        }

        static float Pick(float[] a, int i, float fallback) => a != null && i < a.Length ? a[i] : fallback;

        static void Place(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        /// <summary>The body's place on screen, in world units: the middle of the swirl.</summary>
        Vector2 Center()
        {
            Canvas.ForceUpdateCanvases();
            Vector3 screen = body.rectTransform.position;
            return root.ToWorld(new Vector2(screen.x, screen.y));
        }

        EffectiveStats TitleStats()
        {
            var s = root.Effective;
            s.dustCap = T.dustCount;
            s.spawnRate = T.dustCount * 0.05;
            return s;
        }

        /// <summary>GameRoot's fixed tick while the title is open: the slow swirl, or the fall into the middle while entering.</summary>
        public void TickDust(double dt)
        {
            var t = T;
            var s = TitleStats();
            float ppu = (float)root.gameParams.pixelsPerUnit;
            float k = Entering ? Mathf.Clamp01(enterAge / Mathf.Max(0.01f, t.enterSec)) : 0f;
            float accel = Mathf.Lerp(t.swirlAccelPx, t.enterPullAccelPx, k * k) / ppu;
            var area = root.CameraArea();
            float radius = Mathf.Sqrt(area.width * area.width + area.height * area.height) * 2f;
            forces[0] = new DustForce { at = Center(), radius = radius, radius2 = radius * radius, accel = accel, vortex = Mathf.Lerp(t.swirlShare, 0.2f, k) };
            root.Dust.MaxSpeedMult = Entering ? t.dustSpeedMult + k * 20.0 : t.dustSpeedMult;
            root.Dust.Tick(dt, area, forces[0].at, false, s, forces, 1);
        }

        void Update()
        {
            var t = T;
            SetColumnDustDim(t);
            if (Entering)
            {
                enterAge += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(enterAge / Mathf.Max(0.01f, t.enterSec));
                SetVeil(t.enterVeilAlpha * root.EffectIntensity * k * k);
                if (enterAge >= t.enterSec) FinishEnter();
            }
            else if (fadeAge >= 0f)
            {
                fadeAge += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(fadeAge / Mathf.Max(0.01f, t.enterFadeOutSec));
                SetVeil(veilFrom * (1f - k));
                if (k >= 1f)
                {
                    fadeAge = -1f;
                    veilCanvas.gameObject.SetActive(false);
                }
            }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            var kb = Keyboard.current;
            if (IsOpen && !Entering && kb != null && kb.yKey.wasPressedThisFrame) CycleLayout();
#endif
        }

        bool dimming;

        /// <summary>
        /// 18th pass (30 §9-4): layout B dims the dust behind the left column (UITheme.title columnDust*), easing off
        /// while entering. The dust is drawn over this canvas, so the dust renderers do the dimming (GameRoot.DustDim*).
        /// </summary>
        void SetColumnDustDim(UITitleStyle t)
        {
            bool on = IsOpen && Mathf.Clamp(layout, 0, 2) == 1 && t.columnDustBright < 1f && t.columnDustWidthPx > 0f;
            if (!on)
            {
                if (dimming) root.DustDimBright = 1f;
                dimming = false;
                return;
            }
            dimming = true;
            float scale = canvas.scaleFactor;
            float y = Screen.height * 0.5f;
            float x1 = root.ToWorld(new Vector2(t.columnDustWidthPx * scale, y)).x;
            float x0 = root.ToWorld(new Vector2(t.columnDustWidthPx * Mathf.Clamp01(t.columnDustSolid) * scale, y)).x;
            float k = Entering ? Mathf.Clamp01(enterAge / Mathf.Max(0.01f, t.enterSec)) : 0f;
            root.DustDimX0 = x0;
            root.DustDimX1 = x1;
            root.DustDimBright = Mathf.Lerp(Mathf.Clamp01(t.columnDustBright), 1f, k);
        }

        void SetVeil(float a)
        {
            if (a > 0.001f && !veilCanvas.gameObject.activeSelf) veilCanvas.gameObject.SetActive(true);
            var c = T.enterVeilColor;
            veil.color = new Color(c.r, c.g, c.b, a);
        }

        /// <summary>Y (debug): the next layout, runtime only (UITheme.title.layout is what a launch starts with).</summary>
        public void CycleLayout()
        {
            layout = (Mathf.Clamp(layout, 0, 2) + 1) % 3;
            Layout();
            string name = layout == 0 ? UIStrings.TitleLayoutA : layout == 1 ? UIStrings.TitleLayoutB : UIStrings.TitleLayoutC;
            root.Hud.ShowToast(string.Format(UIStrings.TitleLayoutToast, name));
            Debug.Log("[Title] layout " + name);
        }

        /// <summary>Esc on the title: closes the confirm box or the options.</summary>
        public void OnEscape()
        {
            if (confirm.IsOpen) confirm.Close();
            else if (options.IsOpen) options.Close();
        }

        void Continue() => Enter(root.ContinueFromTitle);

        void NewGame()
        {
            if (hasSave) confirm.Open(() => Enter(root.NewGameFromTitle));
            else Enter(root.NewGameFromTitle);
        }

        void Quit()
        {
            Debug.Log("[Title] quit");
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void Enter(Action action)
        {
            if (Entering) return;
            enterAction = action;
            enterAge = 0f;
            group.interactable = false;
            if (root.Sound != null) root.Sound.Play(SoundIds.TitleEnter);
        }

        void FinishEnter()
        {
            enterAge = -1f;
            veilFrom = veil.color.a;
            fadeAge = 0f;
            var action = enterAction;
            enterAction = null;
            Close();
            action?.Invoke();
        }

        /// <summary>Takes the title down at once (a run started from elsewhere, the bot, the debug new game).</summary>
        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            enterAge = -1f;
            root.Dust.MaxSpeedMult = 1.0;
            options.Close();
            confirm.Close();
            canvas.gameObject.SetActive(false);
            root.Hud.CanvasRect.gameObject.SetActive(true);
        }
    }
}
