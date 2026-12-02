using System.Collections.Generic;

namespace Incremental
{
    /// <summary>Pure helpers behind the result screen's growth highlights (14 §7).</summary>
    public static class ResultMath
    {
        /// <summary>
        /// The run this one is compared with: the most recent run that ran out of time before it, the same run the ratio uses
        /// (12 §10-3). Null when there is none (first full run).
        /// </summary>
        public static RunRecord ComparisonRun(List<RunRecord> history, RunRecord rec)
        {
            if (history == null || rec == null) return null;
            int start = history.IndexOf(rec);
            if (start < 0) start = history.Count;
            for (int i = start - 1; i >= 0; i--)
            {
                var h = history[i];
                if (h != null && h.run < rec.run && Session.CountsForBest(h.endReason)) return h;
            }
            return null;
        }

        /// <summary>
        /// 18th pass (30 §9-4): the run the result screen shows on continue. The last run, unless it was left with "타이틀로"
        /// (quit): then the latest full run before it. With no full run at all, the last run as before. Null without runs.
        /// </summary>
        public static RunRecord SavedScreenRun(List<RunRecord> history)
        {
            if (history == null || history.Count == 0) return null;
            var last = history[history.Count - 1];
            if (last == null || last.endReason != EndReason.Quit) return last;
            for (int i = history.Count - 2; i >= 0; i--)
            {
                var h = history[i];
                if (h != null && Session.IsFullRun(h.endReason)) return h;
            }
            return last;
        }

        /// <summary>Change in the count of a tier against the comparison run (0 without one).</summary>
        public static int Delta(RunRecord rec, RunRecord comparison, int tier) =>
            comparison == null ? 0 : rec.TierCount(tier) - comparison.TierCount(tier);

        /// <summary>The change the result panel shows: increases only; a decrease shows nothing (15 §3).</summary>
        public static int ShownIncrease(RunRecord rec, RunRecord comparison, int tier) => System.Math.Max(0, Delta(rec, comparison, tier));

        /// <summary>
        /// 26 §5.2: true when this run holds the best income and beat an earlier one to get there. A full run only
        /// (the best is kept for those), and never the first full run, which has nothing to beat. Valid for a run that
        /// is already applied to <paramref name="meta"/>.
        /// </summary>
        public static bool IsNewBest(MetaState meta, RunRecord rec)
        {
            if (meta == null || rec == null || !Session.CountsForBest(rec.endReason)) return false;
            if (rec.income <= 0 || rec.income < meta.bestRunIncome) return false;
            return ComparisonRun(meta.runHistory, rec) != null;
        }

        /// <summary>
        /// True when this run made the tier for the first time ever: made now, and the lifetime total before the run
        /// (totalPlanets after it minus this run's count) was 0. Valid for the run just applied to <paramref name="meta"/>.
        /// </summary>
        public static bool IsNewTier(MetaState meta, RunRecord rec, int tier)
        {
            int made = rec != null ? rec.TierCount(tier) : 0;
            if (made <= 0 || meta?.totalPlanets == null) return false;
            // Fragments count on both sides (20 §5), or a tier only fragments ever fill would read as new every run.
            return meta.TotalBodies(tier) - made <= 0;
        }
    }
}
