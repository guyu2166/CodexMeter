using System;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Xml;

namespace LocalQuota {
// https://ippure.com/MyIP-Info-API and https://ippure.com/faq
// Keep only the address, an optional ISO country/region code and IPPure's own score.
internal sealed class IpData {
    public string Address;
    public string CountryCode;
    public bool IsIPv6;
    public double? Risk;
    // Local inverse scale for display. Label as a conversion, never a probability.
    public double? Purity { get { return 100.0 - Risk; } }

    [DataContract] sealed class Response {
        [DataMember(Name="ip")] public string Ip;
        [DataMember(Name="fraudScore")] public string Score;
        [DataMember(Name="countryCode")] public object Region;
    }

    // ISO 3166-1 alpha-2. Ignore provider placeholders (e.g. XX, ZZ) and malformed tags.
    const string Regions=" "+
        "AD AE AF AG AI AL AM AO AQ AR AS AT AU AW AX AZ BA BB BD BE BF BG BH BI BJ BL BM BN BO BQ "+
        "BR BS BT BV BW BY BZ CA CC CD CF CG CH CI CK CL CM CN CO CR CU CV CW CX CY CZ DE DJ DK DM "+
        "DO DZ EC EE EG EH ER ES ET FI FJ FK FM FO FR GA GB GD GE GF GG GH GI GL GM GN GP GQ GR GS "+
        "GT GU GW GY HK HM HN HR HT HU ID IE IL IM IN IO IQ IR IS IT JE JM JO JP KE KG KH KI KM KN "+
        "KP KR KW KY KZ LA LB LC LI LK LR LS LT LU LV LY MA MC MD ME MF MG MH MK ML MM MN MO MP MQ "+
        "MR MS MT MU MV MW MX MY MZ NA NC NE NF NG NI NL NO NP NR NU NZ OM PA PE PF PG PH PK PL PM "+
        "PN PR PS PT PW PY QA RE RO RS RU RW SA SB SC SD SE SG SH SI SJ SK SL SM SN SO SR SS ST SV "+
        "SX SY SZ TC TD TF TG TH TJ TK TL TM TN TO TR TT TV TW TZ UA UG UM US UY UZ VA VC VE VG VI "+
        "VN VU WF WS YE YT ZA ZM ZW ";
    internal static string RegionCode(string raw) {
        if (raw==null || raw.Length!=2) return null;
        foreach(char c in raw) if (!(c>='A'&&c<='Z') && !(c>='a'&&c<='z')) return null;
        string code=raw.ToUpperInvariant();
        return Regions.IndexOf(" "+code+" ",StringComparison.Ordinal)>=0 ? code : null;
    }

    // A deserializer exception can contain fragments of the response, including the IP.
    static FormatException InvalidReply() {
        return new FormatException("Invalid IPPure response.");
    }

    // The Framework JSON reader can stop after the first complete object or
    // tolerate a truncated reply. Check framing before deserializing fields.
    static bool SingleObject(string text) {
        if (text.Length < 2 || text[0] != '{') return false;
        bool quoted = false;
        int depth = 0;
        for (int i = 0; i < text.Length; i++) {
            char c = text[i];
            if (quoted && c == '\\') { ++i; continue; }
            if (c == '"') quoted = !quoted;
            if (quoted) continue;
            if (c == '{') ++depth;
            if (c == '}' && --depth == 0) return i == text.Length - 1;
        }
        return false;
    }

    public static IpData Parse(string json) {
        if (String.IsNullOrEmpty(json) || json.Length > 65536) throw InvalidReply();
        json = json.Trim();
        if (!SingleObject(json)) throw InvalidReply();
        Response reply;
        try {
            var limits = new XmlDictionaryReaderQuotas { MaxDepth=16, MaxStringContentLength=8192 };
            using (var reader = JsonReaderWriterFactory.CreateJsonReader(Encoding.UTF8.GetBytes(json), limits)) {
                var serializer = new DataContractJsonSerializer(typeof(Response));
                reply = (Response)serializer.ReadObject(reader);
                if (!reader.EOF) throw InvalidReply();
            }
        } catch (SerializationException) { throw InvalidReply(); }
          catch (XmlException) { throw InvalidReply(); }
          catch (FormatException) { throw InvalidReply(); }
          catch (ArgumentException) { throw InvalidReply(); }

        string ip = reply == null ? null : reply.Ip;
        if (String.IsNullOrEmpty(ip) || ip.Length > 45) throw InvalidReply();
        // Reject URI wrappers, zone IDs, port suffixes and legacy IPv4 forms.
        foreach (char c in ip)
            if (c != '.' && c != ':' && !Uri.IsHexDigit(c)) throw InvalidReply();
        IPAddress addr;
        if (!IPAddress.TryParse(ip, out addr)) throw InvalidReply();
        bool v6 = addr.AddressFamily == AddressFamily.InterNetworkV6;
        string normalized = addr.ToString();
        if (!v6 && ip != normalized) throw InvalidReply();

        var result = new IpData { Address=normalized, IsIPv6=v6, CountryCode=RegionCode(reply.Region as string) };
        // IPPure explicitly does not score IPv6. Missing scores must never become zero.
        double value;
        if (!v6 && Double.TryParse(reply.Score, NumberStyles.Float, CultureInfo.InvariantCulture, out value)
            && value >= 0 && value <= 100)
            result.Risk = value;
        return result;
    }
}
}
