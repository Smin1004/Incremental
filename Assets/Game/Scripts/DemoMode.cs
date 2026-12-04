using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Incremental
{
    /// <summary>
    /// 31 (19th pass): the booth demo's own pieces. The operator keys (Ctrl+Shift+R 처음으로, Q 종료, O 옵션), which work
    /// in a release build too; the finish screen after the ending (this play's time, bodies made, best body; a click
    /// starts over); the small 시연 버전 mark on the title. Exists only while <see cref="Demo.Active"/>.
    /// </summary>
    public sealed class DemoMode : MonoBehaviour
    {
        GameRoot root;
        DemoProfile profile;
        Canvas badgeCanvas, finishCanvas, guideCanvas;
        TMP_Text timeText, lineText, guideText;
        bool guideHeld, guideDone;
        readonly System.Collections.Generic.List<NodeDef> scratch = new System.Collections.Generic.List<NodeDef>();

        /// <summary>A black hole has fired in this guest's play (the last gate waits for it).</summary>
        public bool BlackHoleSeen { get; private set; }
        float finishAge = -1f;

        public bool FinishShown => finishCanvas != null && finishCanvas.gameObject.activeSelf;

        public void Init(GameRoot gameRoot, DemoProfile demoProfile)
        {
            root = gameRoot;
            profile = demoProfile;
            var ui = root.Ui;
            var th = ui.Theme;
            var d = ui.Direction;

            badgeCanvas = UIBuilder.CreateCanvas("DemoBadge", transform);
            badgeCanvas.sortingOrder = 81;
            var badge = UIBuilder.CreateText("Badge", badgeCanvas.transform, ui.Font, profile.badgeSize, TextAnchor.LowerRight,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-28f, 22f), new Vector2(400f, profile.badgeSize * 1.6f));
            badge.text = UIStrings.DemoBadge;
            badge.color = th.title.subColor;
            badgeCanvas.gameObject.SetActive(false);

            guideCanvas = UIBuilder.CreateCanvas("DemoGuide", transform);
            guideCanvas.sortingOrder = 40;
            guideText = UIBuilder.CreateText("Guide", guideCanvas.transform, ui.FontBold, profile.guideSize, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, profile.guideOffsetPx), new Vector2(1600f, profile.guideSize * 1.6f));
            guideText.color = profile.guideColor;
            guideText.raycastTarget = false;
            guideCanvas.gameObject.SetActive(false);

            finishCanvas = UIBuilder.CreateCanvas("DemoFinish", transform);
            finishCanvas.sortingOrder = 90;
            var cr = (RectTransform)finishCanvas.transform;
            var c = new Vector2(0.5f, 0.5f);
            var veil = UIBuilder.CreateImage("Veil", cr, profile.finishVeil, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            veil.rectTransform.anchorMin = Vector2.zero;
            veil.rectTransform.anchorMax = Vector2.one;
            veil.raycastTarget = true;
            var label = UIBuilder.CreateText("Label", cr, ui.Font, th.sizeBody, TextAnchor.MiddleCenter, c, c,
                new Vector2(0f, profile.finishTimeSize * 0.9f), new Vector2(1200f, th.sizeBody * 2f));
            label.text = UIStrings.DemoFinishTimeLabel;
            label.color = th.title.subColor;
            timeText = UIBuilder.CreateText("Time", cr, ui.FontBold, profile.finishTimeSize, TextAnchor.MiddleCenter, c, c,
                Vector2.zero, new Vector2(1200f, profile.finishTimeSize * 1.4f));
            timeText.color = th.title.titleColor;
            lineText = UIBuilder.CreateText("Line", cr, ui.Font, profile.finishLineSize, TextAnchor.MiddleCenter, c, c,
                new Vector2(0f, -profile.finishTimeSize * 0.9f), new Vector2(1600f, profile.finishLineSize * 2f));
            lineText.color = d.text;
            var hint = UIBuilder.CreateText("Hint", cr, ui.Font, th.sizeSmall, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 60f), new Vector2(1200f, th.sizeSmall * 2f));
            hint.text = UIStrings.DemoFinishHint;
            hint.color = th.title.subColor;
            finishCanvas.gameObject.SetActive(false);
        }

        /// <summary>The finish screen: the time this guest took (play clock, the title and menus left out), bodies, best body.</summary>
        public void ShowFinish()
        {
            var m = root.Meta;
            long bodies = 0;
            if (m.totalPlanets != null) foreach (var n in m.totalPlanets) bodies += n;
            int sec = (int)System.Math.Round(m.playClockSec);
            timeText.text = string.Format(UIStrings.DemoFinishTime, sec / 60, sec % 60);
            lineText.text = string.Format(UIStrings.DemoFinishLine, Fmt.Num(bodies), UIStrings.TierName(Mathf.Max(1, m.highestTierCreated)));
            root.Hud.CanvasRect.gameObject.SetActive(false);
            finishCanvas.gameObject.SetActive(true);
            finishAge = 0f;
            Debug.Log($"[Demo] finished in {sec / 60}:{sec % 60:00} of play, {m.runCount} runs, {bodies} bodies, best tier {m.highestTierCreated}");
        }

        public void HideFinish()
        {
            finishCanvas.gameObject.SetActive(false);
            finishAge = -1f;
            ResetPlay();
        }

        /// <summary>A new play: the next guest gets the first-run guide again, and has seen no black hole.</summary>
        public void ResetPlay()
        {
            guideHeld = false;
            guideDone = false;
            BlackHoleSeen = false;
        }

        public void OnAbilityTriggered(Ability a)
        {
            if (a.Def.id == "blackhole") BlackHoleSeen = true;
            Debug.Log($"[Demo] {a.Def.id} fired in run {root.Meta.runCount} at {root.Run.elapsed:F1} s (number {a.FiredThisRun})");
        }

        /// <summary>20th pass B: the gate of the last ring before a black hole was seen.</summary>
        public bool GateBlocked(NodeDef n) =>
            n != null && n.IsGate && n.tier == root.celestialTable.MaxTier && profile.lastGateNeedsBlackHole && !BlackHoleSeen;

        /// <summary>What 추천 구매 buys next, or null.</summary>
        public NodeDef NextPick()
        {
            bool blocked = GateBlocked(Shop.NextGate(root.nodeTable, root.Meta));
            return Shop.RecommendedNext(root.nodeTable, root.Meta, scratch, profile.recommendBuysUnlocks, blocked);
        }

        /// <summary>The next gate when it can be bought now, or null.</summary>
        public NodeDef GateToBuy()
        {
            var g = Shop.NextGate(root.nodeTable, root.Meta);
            return g != null && !GateBlocked(g) && Shop.CanBuy(root.nodeTable, root.Meta, g.id) ? g : null;
        }

        /// <summary>추천 구매: <see cref="NextPick"/> until there is none. Returns the levels bought.</summary>
        public int RecommendedBuy()
        {
            int levels = 0;
            for (int guard = 0; guard < 10000; guard++)
            {
                var n = NextPick();
                if (n == null || !root.TryBuy(n.id)) break;
                levels++;
            }
            return levels;
        }

        /// <summary>The bot between demo runs: what a guest gets by pressing the button until nothing is left, gates included.</summary>
        public int BuyAll()
        {
            int bought = 0;
            for (int guard = 0; guard < 50; guard++)
            {
                bought += RecommendedBuy();
                var g = GateToBuy();
                if (g == null || !root.TryBuy(g.id)) break;
                bought++;
            }
            return bought;
        }

        /// <summary>
        /// 31 §2-2: "마우스를 누르고 있으세요" on the first run until the guest holds, then "먼지가 모이면 천체가 됩니다"
        /// until the first body; then gone for this play.
        /// </summary>
        void TickGuide()
        {
            bool show = false;
            var run = root.Run;
            if (!guideDone && root.Phase == GamePhase.Run && run != null && !root.EndingActive && !root.Paused)
            {
                int made = 0;
                if (run.planetCounts != null) foreach (var n in run.planetCounts) made += n;
                if (root.Meta.totalPlanets != null) foreach (var n in root.Meta.totalPlanets) made += n;
                if (made > 0) guideDone = true;
                else
                {
                    if (run.holding) guideHeld = true;
                    guideText.text = guideHeld ? UIStrings.DemoGuideGather : UIStrings.DemoGuideHold;
                    show = true;
                }
            }
            if (guideCanvas.gameObject.activeSelf != show) guideCanvas.gameObject.SetActive(show);
        }

        void Update()
        {
            badgeCanvas.gameObject.SetActive(root.Title != null && root.Title.IsOpen);
            TickGuide();

            var kb = Keyboard.current;
            if (kb != null && (kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed) && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed))
            {
                if (kb.rKey.wasPressedThisFrame) root.DemoRestart();
                else if (kb.oKey.wasPressedThisFrame) root.Menu.OpenOptionsOnly();
                else if (kb.qKey.wasPressedThisFrame) Quit();
            }

            if (finishAge < 0f) return;
            finishAge += Time.unscaledDeltaTime;
            // A second's grace, so the click that ended the sequence does not skip the record.
            if (finishAge < 1f) return;
            var mouse = Mouse.current;
            bool press = (mouse != null && mouse.leftButton.wasReleasedThisFrame) || (kb != null && kb.spaceKey.wasPressedThisFrame);
            if (press) root.DemoRestart();
        }

        static void Quit()
        {
            Debug.Log("[Demo] operator quit");
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
