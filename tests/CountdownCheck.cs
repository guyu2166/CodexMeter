using System;
using LocalQuota;

// Offline countdown tests. Fixed UTC instants require no sleep or clock changes.
internal static class CountdownCheck {
    const string Suffix = "\u540e\u91cd\u7f6e"; // after the remaining interval
    const string Pending = "\u5f85\u67e5";
    static int checks;

    static void Expect(string name, string actual, string expected) {
        if (!String.Equals(actual, expected, StringComparison.Ordinal))
            throw new InvalidOperationException(String.Format(
                "{0}: expected '{1}', got '{2}'", name, expected, actual ?? "(null)"));
        ++checks;
    }

    static void Check(WindowQuota row, DateTime utcNow, string remaining, string label) {
        string tag = (row.Seconds.HasValue ? row.Seconds.Value.ToString() : "missing") +
                     " at " + utcNow.ToString("o");
        Expect("Remaining " + tag, row.Remaining(utcNow), remaining);
        Expect("ResetLabel " + tag, row.ResetLabel(utcNow), label);
    }

    static void Boundaries(long seconds, DateTime reset, int duration) {
        var row = new WindowQuota { Duration = duration, Used = 32, Seconds = seconds };
        if (duration == 10080) {
            Check(row, reset.AddDays(-6).AddTicks(1), "5d", "5d" + Suffix);
            Check(row, reset.AddDays(-5), "5d", "5d" + Suffix);
            Check(row, reset.AddDays(-1), "1d", "1d" + Suffix);
            Check(row, reset.AddDays(-1).AddTicks(1), "23h", "23h" + Suffix);
            Check(row, reset.AddHours(-23), "23h", "23h" + Suffix);
        }
        Check(row, reset.AddHours(-5), "5h", "5h" + Suffix);
        Check(row, reset.AddHours(-1), "1h", "1h" + Suffix);
        Check(row, reset.AddHours(-1).AddTicks(1), "59m", "59m" + Suffix);
        Check(row, reset.AddSeconds(-779), "12m", "12m" + Suffix);
        Check(row, reset.AddMinutes(-12), "12m", "12m" + Suffix);
        Check(row, reset.AddSeconds(-60), "1m", "1m" + Suffix);
        Check(row, reset.AddSeconds(-60).AddTicks(1), "<1m", "<1m" + Suffix);
        Check(row, reset.AddSeconds(-1), "<1m", "<1m" + Suffix);
        Check(row, reset.AddTicks(-1), "<1m", "<1m" + Suffix);
        Check(row, reset, "", Pending);
        Check(row, reset.AddTicks(1), "", Pending);
        Check(row, reset.AddDays(1), "", Pending);
        row.Seconds = null;
        Check(row, reset, "", "");
    }

    static void CheckSummary() {
        // Summary reads the clock internally. Keep samples well away from unit changes.
        DateTime epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        long now = (DateTime.UtcNow - epoch).Ticks / TimeSpan.TicksPerSecond;
        var week = new WindowQuota { Duration = 10080, Used = 35, Seconds = now + 132 * 3600 };
        var five = new WindowQuota { Duration = 300, Used = 70, Seconds = now + 210 * 60 };
        var summary = new Reading(week, five).Summary;
        if (!summary.Contains(week.Time + " 5d" + Suffix) || !summary.Contains(five.Time + " 3h" + Suffix))
            throw new InvalidOperationException("missing or mismatched countdown in dual summary: " + summary);
        ++checks;
        five.Seconds = now - 3600;
        summary = new Reading(five).Summary;
        if (!summary.Contains(Pending) || summary.Contains(Suffix))
            throw new InvalidOperationException("incorrect expired summary: " + summary);
        ++checks;
        five.Seconds = null;
        summary = new Reading(five).Summary;
        if (summary.Contains(Pending) || summary.Contains(Suffix))
            throw new InvalidOperationException("invented countdown in summary: " + summary);
        ++checks;
    }

    static int Main() {
        try {
            // Check both sides of the wall clock to catch accidental use of Due/UtcNow.
            Boundaries(951782400L, new DateTime(2000, 2, 29, 0, 0, 0, DateTimeKind.Utc), 10080);
            Boundaries(4102444800L, new DateTime(2100, 1, 1, 0, 0, 0, DateTimeKind.Utc), 300);
            CheckSummary();
            Console.WriteLine("Countdown checks: {0} passed", checks);
            return 0;
        } catch (Exception ex) {
            Console.Error.WriteLine("CountdownCheck failed: " + ex.GetBaseException().Message);
            return 1;
        }
    }
}
