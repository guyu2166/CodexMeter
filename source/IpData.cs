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
// Retain only the address and IPPure's own score. Never retain the raw reply.
internal sealed class IpData {
    public string Address;
    public bool IsIPv6;
    public double? Risk;
    // Local inverse scale for display. Label as a conversion, never a probability.
    public double? Purity { get { return 100.0 - Risk; } }

    [DataContract] sealed class Response {
        [DataMember(Name="ip")] public string Ip;
        [DataMember(Name="fraudScore")] public string Score;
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

        var result = new IpData { Address=normalized, IsIPv6=v6 };
        // IPPure explicitly does not score IPv6. Missing scores must never become zero.
        double value;
        if (!v6 && Double.TryParse(reply.Score, NumberStyles.Float, CultureInfo.InvariantCulture, out value)
            && value >= 0 && value <= 100)
            result.Risk = value;
        return result;
    }
}
}
