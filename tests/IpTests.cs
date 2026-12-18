using System;
using System.Globalization;
using System.Threading;
using LocalQuota;

// Offline fixtures use only documentation addresses (RFC 5737 and RFC 3849).
internal static class IpTests {
    static int passed;
    static void Check(bool result, string test) {
        if (!result) throw new Exception("IPPure test failed: " + test);
        ++passed;
    }
    static IpData Sample(string score) {
        return IpData.Parse("{\"ip\":\"192.0.2.11\",\"fraudScore\":" + score + "}");
    }
    static void Reject(string input, string name) {
        try { IpData.Parse(input); }
        catch (FormatException e) {
            Check(e.InnerException == null && e.Message == "Invalid IPPure response.", name);
            return;
        }
        throw new Exception("IPPure accepted invalid input: " + name);
    }
    static int Main() {
        var a = IpData.Parse(" \n{\"country\":\"TEST\",\"ip\":\"192.0.2.11\",\"asn\":0,\"fraudScore\":73,\"cfScore\":41}\r\n");
        Check(a.Address == "192.0.2.11" && !a.IsIPv6, "IPv4");
        Check(a.Risk == 73 && a.Purity == 27, "risk and local conversion");
        Check(Sample("0").Purity == 100, "valid zero");
        Check(Sample("100").Purity == 0, "valid maximum");
        Check(Sample("\"43\"").Risk == 43, "numeric string");
        var culture = Thread.CurrentThread.CurrentCulture;
        try {
            Thread.CurrentThread.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            Check(Sample("13.5").Purity == 86.5, "invariant decimal");
        } finally { Thread.CurrentThread.CurrentCulture = culture; }
        foreach (string v in new [] {"null", "-1", "101", "true", "\"\"", "\"unknown\"", "\"NaN\"", "\"Infinity\"", "\"0,2\""}) {
            var b = Sample(v);
            Check(b.Risk == null && b.Purity == null && b.Address == a.Address, "unavailable score " + v);
        }
        Check(IpData.Parse("{\"ip\":\"192.0.2.11\",\"nested\":{\"fraudScore\":19},\"cfScore\":1}").Risk == null, "missing/not a Cloudflare score");
        Check(IpData.Parse("{\"ignored\":\"\\\"} {\\\\\",\"ip\":\"192.0.2.11\",\"fraudScore\":10}").Risk == 10, "quoted delimiters");
        Reject("{\"ip\":\"192.0.2.11\",\"extra\":" + new string('[', 50) + "1" + new string(']', 50) + "}", "nesting limit");
        var v6 = IpData.Parse("{\"ip\":\"2001:0db8:0:0:0:0:0:15\",\"fraudScore\":0}");
        Check(v6.IsIPv6 && v6.Address == "2001:db8::15" && v6.Risk == null && v6.Purity == null, "IPv6 unscored");
        int i = 0;
        foreach (string bad in new [] {null, "", " ", "[]", "null", "{}", "{\"ip\":null}", "{\"ip\":10}",
            "{\"error\":\"no IP\"}", "<html>error</html>", "{\"ip\":\"192.0.2.11\"", "{\"ip\":\"192.0.2.11\"}{}",
            "{\"ip\":\"192.0.2.11\",\"ip\":\"192.0.2.12\"}", new string(' ', 65536) + "{\"ip\":\"192.0.2.11\"}"})
            Reject(bad, "malformed response " + ++i);
        foreach (string bad in new [] {"", "192.0.2.999", "192.0.02.11", "192.1", "0xC000020B", "192.0.2.11:80",
            "foo.invalid", "192.0.2.11\\n", "2001:db8::1%3", "[2001:db8::1]:443", "2001::db8::1"})
            Reject("{\"ip\":\"" + bad + "\"}", "bad address " + ++i);
        Console.WriteLine("IPPure checks: " + passed + " passed");
        return 0;
    }
}
