using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Incremental
{
    /// <summary>A horizontal slider drawn as a UIPanel bar (26 §4): drag or click anywhere on it to set 0..1.</summary>
    public sealed class UISlider : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        UIShape bar;
        public float Value { get; private set; }
        public Action<float> Changed;
        public Action Released;

        public static UISlider Create(GameRoot root, string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var shape = UIBuilder.CreateShape(name, parent, root.Ui, UIRole.Bar, anchor, pivot, pos, size);
            shape.raycastTarget = true;
            var s = shape.gameObject.AddComponent<UISlider>();
            s.bar = shape;
            return s;
        }

        public void Set(float v)
        {
            Value = Mathf.Clamp01(v);
            bar.Fill = Value;
        }

        void At(PointerEventData e)
        {
            var rt = bar.rectTransform;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, e.pressEventCamera, out var local)) return;
            float w = Mathf.Max(1f, rt.rect.width);
            Set((local.x - rt.rect.xMin) / w);
            Changed?.Invoke(Value);
        }

        public void OnPointerDown(PointerEventData e) => At(e);
        public void OnDrag(PointerEventData e) => At(e);
        public void OnPointerUp(PointerEventData e) => Released?.Invoke();
    }

    /// <summary>
    /// 30 §5: the options panel, volumes only for now (master, effects, music, and the mute). Every change is heard at
    /// once; settings.json is written when a slider is let go and when the panel closes. The other options of the
    /// release (effect intensity, hold toggle, notation, resolution, language) go on this same panel later.
    /// </summary>
    public sealed class OptionsPanel
    {
        readonly GameRoot root;
        readonly GameObject go;
        readonly UISlider master, sfx, bgm;
        readonly TMP_Text muteLabel;
        public bool IsOpen => go.activeSelf;
        public Action Closed;

        public OptionsPanel(GameRoot root, Transform parent)
        {
            this.root = root;
            var ui = root.Ui;
            var th = ui.Theme;
            var t = th.title;
            var c = new Vector2(0.5f, 0.5f);
            var veil = UIBuilder.CreateImage("OptionsVeil", parent, t.veil, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            veil.rectTransform.anchorMin = Vector2.zero;
            veil.rectTransform.anchorMax = Vector2.one;
            veil.raycastTarget = true;
            go = veil.gameObject;
            var panel = UIBuilder.CreateShape("Options", veil.transform, ui, UIRole.Panel, c, c, Vector2.zero, t.panelSize);
            var head = UIBuilder.CreateText("Title", panel.transform, ui.FontBold, th.sizeTitle, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -24f), new Vector2(t.panelSize.x, th.sizeTitle * 1.5f));
            head.text = UIStrings.OptionsTitle;
            head.color = ui.Direction.text;
            float y = -24f - th.sizeTitle * 1.5f - 16f;
            master = Row(panel.transform, UIStrings.OptionsMaster, ref y, v => { root.Settings.masterVolume = v; });
            sfx = Row(panel.transform, UIStrings.OptionsSfx, ref y, v => { root.Settings.sfxVolume = v; });
            bgm = Row(panel.transform, UIStrings.OptionsBgm, ref y, v => { root.Settings.bgmVolume = v; });
            var mute = UIButton.Create(root, "Mute", panel.transform, UIStrings.OptionsMute, null, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, y - 8f), new Vector2(t.sliderWidth + 160f, t.menuButtonSize.y), ToggleMute);
            muteLabel = mute.GetComponentInChildren<TMP_Text>();
            UIButton.Create(root, "Close", panel.transform, UIStrings.MenuBack, "Esc", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 24f), t.menuButtonSize, Close);
            go.SetActive(false);
        }

        UISlider Row(Transform panel, string label, ref float y, Action<float> set)
        {
            var ui = root.Ui;
            var th = ui.Theme;
            var t = th.title;
            float left = -(t.sliderWidth + 160f) * 0.5f;
            var text = UIBuilder.CreateText(label, panel, ui.Font, th.sizeBody, TextAnchor.MiddleLeft, new Vector2(0.5f, 1f), new Vector2(0f, 0.5f),
                new Vector2(left, y - t.rowHeight * 0.5f), new Vector2(150f, t.rowHeight));
            text.text = label;
            text.color = ui.Direction.textDim;
            var s = UISlider.Create(root, label + "Slider", panel, new Vector2(0.5f, 1f), new Vector2(0f, 0.5f),
                new Vector2(left + 160f, y - t.rowHeight * 0.5f), new Vector2(t.sliderWidth, t.sliderHeight));
            s.Changed = set;
            s.Released = () => root.SaveSettings();
            y -= t.rowHeight;
            return s;
        }

        void ToggleMute()
        {
            root.Settings.muted = !root.Settings.muted;
            root.SaveSettings();
            Refresh();
        }

        void Refresh()
        {
            master.Set(root.Settings.masterVolume);
            sfx.Set(root.Settings.sfxVolume);
            bgm.Set(root.Settings.bgmVolume);
            muteLabel.text = UIStrings.OptionsMute + ": " + (root.Settings.muted ? UIStrings.On : UIStrings.Off);
        }

        public void Open()
        {
            Refresh();
            go.transform.SetAsLastSibling();
            go.SetActive(true);
        }

        public void Close()
        {
            if (!IsOpen) return;
            go.SetActive(false);
            root.SaveSettings();
            Closed?.Invoke();
        }
    }

    /// <summary>A question with two answers over a veil (30 §4: the new game over a save).</summary>
    public sealed class ConfirmBox
    {
        readonly GameObject go;
        Action yes;
        public bool IsOpen => go.activeSelf;

        public ConfirmBox(GameRoot root, Transform parent, string question, string yesLabel, string noLabel)
        {
            var ui = root.Ui;
            var th = ui.Theme;
            var t = th.title;
            var c = new Vector2(0.5f, 0.5f);
            var veil = UIBuilder.CreateImage("ConfirmVeil", parent, t.veil, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            veil.rectTransform.anchorMin = Vector2.zero;
            veil.rectTransform.anchorMax = Vector2.one;
            veil.raycastTarget = true;
            go = veil.gameObject;
            var panel = UIBuilder.CreateShape("Confirm", veil.transform, ui, UIRole.Panel, c, c, Vector2.zero, t.confirmSize);
            var text = UIBuilder.CreateText("Question", panel.transform, ui.Font, th.sizeLarge, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -40f), new Vector2(t.confirmSize.x - 40f, th.sizeLarge * 2f));
            text.text = question;
            text.color = ui.Direction.text;
            float w = (t.confirmSize.x - 80f) * 0.5f;
            UIButton.Create(root, "Yes", panel.transform, yesLabel, null, new Vector2(0.5f, 0f), new Vector2(1f, 0f), new Vector2(-10f, 30f),
                new Vector2(w, t.menuButtonSize.y), () => { go.SetActive(false); yes?.Invoke(); });
            UIButton.Create(root, "No", panel.transform, noLabel, "Esc", new Vector2(0.5f, 0f), new Vector2(0f, 0f), new Vector2(10f, 30f),
                new Vector2(w, t.menuButtonSize.y), Close);
            go.SetActive(false);
        }

        public void Open(Action onYes)
        {
            yes = onYes;
            go.transform.SetAsLastSibling();
            go.SetActive(true);
        }

        public void Close() => go.SetActive(false);
    }

    /// <summary>
    /// 30 §5 최소 Esc 메뉴: continue / options / to the title / quit. Esc opens it on the run, result and tree screens and
    /// closes it again (or the options on top of it). During a run the run is paused while it is open, and the time it is
    /// open is not counted on the play clock (30 §8). To the title saves; from a run it ends the run as quitting does
    /// (the held mass released, the income kept, no result screen).
    /// </summary>
    public sealed class MenuView : MonoBehaviour
    {
        GameRoot root;
        Canvas canvas;
        GameObject menu;
        OptionsPanel options;
        public bool IsOpen => canvas != null && canvas.gameObject.activeSelf;

        public void Init(GameRoot gameRoot)
        {
            root = gameRoot;
            var ui = root.Ui;
            var th = ui.Theme;
            var t = th.title;
            canvas = UIBuilder.CreateCanvas("EscMenu", transform);
            canvas.sortingOrder = 85;
            var cr = (RectTransform)canvas.transform;
            var c = new Vector2(0.5f, 0.5f);
            var veil = UIBuilder.CreateImage("Veil", cr, t.veil, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            veil.rectTransform.anchorMin = Vector2.zero;
            veil.rectTransform.anchorMax = Vector2.one;
            veil.raycastTarget = true;
            menu = veil.gameObject;
            var panel = UIBuilder.CreateShape("Menu", veil.transform, ui, UIRole.Panel, c, c, Vector2.zero, t.menuPanelSize);
            var head = UIBuilder.CreateText("Title", panel.transform, ui.FontBold, th.sizeTitle, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -22f), new Vector2(t.menuPanelSize.x, th.sizeTitle * 1.5f));
            head.text = UIStrings.MenuPaused;
            head.color = ui.Direction.text;
            // 31 §5: the booth demo has 계속 / 처음으로 only (options and quit are the operator's keys).
            string[] labels = Demo.Active
                ? new[] { UIStrings.MenuResume, UIStrings.MenuRestart }
                : new[] { UIStrings.MenuResume, UIStrings.MenuOptions, UIStrings.MenuToTitle, UIStrings.MenuQuit };
            Action[] actions = Demo.Active
                ? new Action[] { Close, () => root.DemoRestart() }
                : new Action[] { Close, OpenOptions, ToTitle, Quit };
            float y = -22f - th.sizeTitle * 1.5f - 12f;
            for (int i = 0; i < labels.Length; i++)
            {
                UIButton.Create(root, "Menu" + i, panel.transform, labels[i], i == 0 ? "Esc" : null, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, y), t.menuButtonSize, actions[i]);
                y -= t.menuButtonSize.y + t.menuGapPx;
            }
            options = new OptionsPanel(root, cr);
            options.Closed = () => menu.SetActive(true);
            canvas.gameObject.SetActive(false);
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null || !kb.escapeKey.wasPressedThisFrame) return;
            if (root.Title != null && root.Title.IsOpen)
            {
                root.Title.OnEscape();
                return;
            }
            if (IsOpen)
            {
                if (options.IsOpen) options.Close();
                else Close();
                return;
            }
            if (root.Gallery != null && root.Gallery.IsOpen) return;
            Open();
        }

        public void Open()
        {
            canvas.gameObject.SetActive(true);
            menu.SetActive(true);
            Debug.Log("[Menu] Esc menu open" + (root.Phase == GamePhase.Run ? ": the run is paused" : ""));
        }

        public void Close()
        {
            if (options.IsOpen) options.Close();
            canvas.gameObject.SetActive(false);
        }

        void OpenOptions()
        {
            menu.SetActive(false);
            options.Open();
        }

        /// <summary>31 §5 Ctrl+Shift+O: the volumes on their own (closing them closes the menu too).</summary>
        public void OpenOptionsOnly()
        {
            if (options.IsOpen) return;
            canvas.gameObject.SetActive(true);
            OpenOptions();
            options.Closed = () =>
            {
                options.Closed = () => menu.SetActive(true);
                canvas.gameObject.SetActive(false);
            };
        }

        void ToTitle()
        {
            Close();
            root.GoToTitle();
        }

        void Quit()
        {
            Debug.Log("[Menu] quit");
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
