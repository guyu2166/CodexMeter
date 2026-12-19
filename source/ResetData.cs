using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace LocalQuota {
// Timestamps are UTC. A deadline passing is never proof of a completed reset.
internal sealed class ResetRecord {
    internal DateTime? AtUtc, AnnouncedUtc;
    internal string Stage, Bound, Scope, Occasion;

    // Recheck cached notices while the panel is open, even between web samples.
    internal bool Current(DateTime nowUtc) {
        if (Stage=="completed" || !AnnouncedUtc.HasValue || AnnouncedUtc.Value>nowUtc ||
            nowUtc-AnnouncedUtc.Value>=TimeSpan.FromDays(7)) return false;
        if (Stage=="rolling_out" || !AtUtc.HasValue || nowUtc<AtUtc.Value) return true;
        return Bound=="around" && nowUtc-AtUtc.Value<=TimeSpan.FromHours(1);
    }
    internal bool Awaiting(DateTime nowUtc) {
        return Current(nowUtc) && Stage!="rolling_out" && !AtUtc.HasValue &&
            nowUtc-AnnouncedUtc.Value>TimeSpan.FromDays(1);
    }
}

internal sealed class ResetData {
    internal ResetRecord[] History=new ResetRecord[0];
    internal ResetRecord Pending;

    // Only public event metadata. Never interpret links, posts, translations or embedded HTML.
    [DataContract] sealed class Feed {
        [DataMember(Name="events")] public Entry[] Events;
    }
    [DataContract] sealed class Entry {
        [DataMember(Name="id")] public string Id;
        [DataMember(Name="tool")] public string Tool;
        [DataMember(Name="type")] public string Type;
        [DataMember(Name="stage")] public string Stage;
        [DataMember(Name="scope")] public string Scope;
        [DataMember(Name="occasion")] public string Occasion;
        [DataMember(Name="announcedAt")] public string Announced;
        [DataMember(Name="completedAt")] public string Completed;
        [DataMember(Name="forecast")] public Forecast Forecast;
    }
    [DataContract] sealed class Forecast {
        [DataMember(Name="at")] public string At;
        [DataMember(Name="bound")] public string Bound;
    }
    static DateTime? Timestamp(string value) {
        DateTimeOffset t;
        if (String.IsNullOrEmpty(value) || value.Length>33 ||
            !(value.EndsWith("Z",StringComparison.Ordinal) ||
              (value.Length>=6 && (value[value.Length-6]=='+' || value[value.Length-6]=='-')))) return null;
        if (!DateTimeOffset.TryParseExact(value,"yyyy-MM-dd'T'HH:mm:ss.FFFFFFFK",
            CultureInfo.InvariantCulture,DateTimeStyles.AdjustToUniversal,out t)) return null;
        // Exclude impossible product dates and leave room for the Beijing display offset.
        return t.Year>=2000 && t.Year<=2100 ? t.UtcDateTime : (DateTime?)null;
    }
    static string Label(string value) {
        if (String.IsNullOrEmpty(value) || value.Length>64 ||
            !Regex.IsMatch(value,@"\A[\p{L}\p{Nd} ./+·_、，,（）()&-]+\z")) return "";
        return value.Trim();
    }
    static ResetRecord Record(Entry e,DateTime? at,string bound) {
        return new ResetRecord { AtUtc=at, Bound=bound, Stage=e.Stage, AnnouncedUtc=Timestamp(e.Announced),
            Scope=Label(e.Scope), Occasion=Label(e.Occasion) };
    }

    static ResetData Build(Entry[] events,DateTime nowUtc) {
        if (events==null || events.Length>2048) return null;
        var completed=new List<ResetRecord>();
        var notices=new List<Entry>();
        var byId=new Dictionary<string,ResetRecord>(StringComparer.Ordinal);
        var withdrawn=new HashSet<string>(StringComparer.Ordinal);
        foreach (var e in events) {
            if (e==null || e.Tool!="codex" || e.Type!="usage_reset" ||
                (e.Id!=null && e.Id.Length>128)) continue;
            if (e.Stage=="cancelled" || e.Stage=="canceled" || e.Stage=="withdrawn") {
                if (!String.IsNullOrEmpty(e.Id)) withdrawn.Add(e.Id);
            } else if (e.Stage=="completed") {
                var when=Timestamp(e.Completed);
                if (!when.HasValue || when.Value>nowUtc) continue;
                var record=Record(e,when,"");
                if (record.AnnouncedUtc>when) continue;
                if (String.IsNullOrEmpty(e.Id)) completed.Add(record);
                else {
                    ResetRecord prior;
                    if (!byId.TryGetValue(e.Id,out prior) || record.AtUtc>prior.AtUtc) byId[e.Id]=record;
                }
            } else if ((e.Stage=="scheduled" || e.Stage=="rolling_out" || e.Stage=="announced") &&
                        String.IsNullOrEmpty(e.Completed)) notices.Add(e);
        }
        // The site's history flag marks archived records, not completion. Sort by actual completion.
        completed.AddRange(byId.Values);
        completed.Sort(delegate(ResetRecord a,ResetRecord b) {
            int order=Nullable.Compare(b.AtUtc,a.AtUtc);
            return order!=0 ? order : (b.Scope.Length+b.Occasion.Length).CompareTo(a.Scope.Length+a.Occasion.Length);
        });
        var latest=new List<ResetRecord>(3);
        foreach (var record in completed) {
            if (latest.Count==0 || latest[latest.Count-1].AtUtc!=record.AtUtc) latest.Add(record);
            if (latest.Count==3) break;
        }
        var result=new ResetData { History=latest.ToArray() };
        bool valid=completed.Count!=0 || withdrawn.Count!=0;
        foreach (var e in notices) {
            if (!String.IsNullOrEmpty(e.Id) && (byId.ContainsKey(e.Id) || withdrawn.Contains(e.Id))) continue;
            var f=e.Forecast;
            string bound=f==null?"":f.Bound;
            if (String.IsNullOrEmpty(bound) || bound=="exact") bound="at";
            var at=f==null?null:Timestamp(f.At);
            var notice=Record(e,at,bound);
            if (!notice.AnnouncedUtc.HasValue) continue;
            valid=true;
            // A reset may finish early, even with a different event ID. The next
            // round can be announced at the exact instant its predecessor finishes.
            if (notice.AnnouncedUtc>nowUtc || (latest.Count!=0 && notice.AnnouncedUtc<latest[0].AtUtc)) continue;
            if (at<notice.AnnouncedUtc || (bound!="before" && bound!="around" && bound!="after" && bound!="at"))
                notice.AtUtc=null;
            if (result.Pending==null || notice.AnnouncedUtc>result.Pending.AnnouncedUtc ||
                (notice.AnnouncedUtc==result.Pending.AnnouncedUtc && notice.Stage=="rolling_out"))
                result.Pending=notice;
        }
        // Once the latest notice expires, do not revive an older forecast or
        // manufacture a completion time from a deadline.
        if (result.Pending!=null && !result.Pending.Current(nowUtc)) result.Pending=null;
        return valid ? result : null;
    }

    internal static ResetData Parse(string input) { return Parse(input,DateTime.UtcNow); }
    internal static ResetData Parse(string input,DateTime nowUtc) {
        if (String.IsNullOrEmpty(input) || input.Length>2*1024*1024) return null;
        string json=input.TrimStart('\uFEFF').Trim();
        if (!RadarData.Complete(json)) return null;
        var limits=new XmlDictionaryReaderQuotas { MaxDepth=24,MaxStringContentLength=65536,MaxArrayLength=4096 };
        try {
            var serializer=new DataContractJsonSerializer(typeof(Feed));
            using (var reader=JsonReaderWriterFactory.CreateJsonReader(Encoding.UTF8.GetBytes(json),limits)) {
                var feed=(Feed)serializer.ReadObject(reader);
                return feed==null || !reader.EOF ? null : Build(feed.Events,nowUtc);
            }
        } catch (SerializationException) { return null; }
          catch (XmlException) { return null; }
          catch (FormatException) { return null; }
          catch (OverflowException) { return null; }
          catch (ArgumentException) { return null; }
    }
}
}
