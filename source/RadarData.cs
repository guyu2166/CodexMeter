using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace LocalQuota {
internal sealed class RadarValue {
    public double Score;
    public double? Cost;       // Website reference USD, not personal account usage.
    public double? Minutes;
}

internal sealed class RadarRow {
    public string Name;
    public double? Average;
    public RadarValue[] Cells = new RadarValue[RadarData.Efforts.Length];
}

internal sealed class RadarData {
    public static readonly string[] Efforts = {
        "PERSISTENT", "ULTRA", "MAX", "XHIGH", "HIGH", "MEDIUM", "LOW"
    };
    public RadarRow[] Rows;
    public DateTime? AsOfUtc;  // Completion of the station's benchmark round.

    [DataContract] sealed class Overview {
        [DataMember(Name="scores")] public Round Scores;
    }
    [DataContract] sealed class Round {
        [DataMember(Name="rows")] public Entry[] Rows;
        [DataMember(Name="author_test_interval")] public Interval Period;
    }
    [DataContract] sealed class Interval {
        [DataMember(Name="completed_at")] public string End;
    }
    [DataContract] sealed class Entry {
        [DataMember(Name="model")] public string Model;
        [DataMember(Name="effort")] public string Effort;
        [DataMember(Name="score150")] public double? Score;
        [DataMember(Name="score_display")] public string Display;
        [DataMember(Name="cost_usd")] public double? Cost;
        [DataMember(Name="model_elapsed_seconds")] public double? Seconds;
    }

    // Read the embedded overview only. Never run remote code or load linked assets.
    static string Extract(string input) {
        if (String.IsNullOrEmpty(input) || input.Length > 4*1024*1024) return null;
        int start=0;
        while (start<input.Length && (Char.IsWhiteSpace(input[start]) || input[start]=='\uFEFF')) start++;
        if (start>=input.Length) return null;
        const int limit=512*1024;
        if (input[start]=='{') return input.Length-start<=limit ? input.Substring(start) : null;

        int marker=input.IndexOf("home-overview-data", StringComparison.Ordinal);
        if (marker<0) return null;
        int left=input.LastIndexOf('<',marker), right=input.IndexOf('>',marker);
        if (left<0 || right<0 || right-left>512) return null;
        string tag=input.Substring(left,right-left+1);
        if (!tag.StartsWith("<script ",StringComparison.OrdinalIgnoreCase) ||
            !Regex.IsMatch(tag,@"\sid\s*=\s*[""']home-overview-data[""']",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant) ||
            !Regex.IsMatch(tag,@"\stype\s*=\s*[""']application/json[""']",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant)) return null;
        int end=input.IndexOf("</script>",right+1,StringComparison.OrdinalIgnoreCase);
        if (end<=right+1 || end-right-1>limit) return null;
        return input.Substring(right+1,end-right-1);
    }

    static string Label(string id) {
        if (String.IsNullOrEmpty(id) || id.Length>40 || !Regex.IsMatch(id,@"\A[a-zA-Z0-9]+(?:[.-][a-zA-Z0-9]+)*\z")) return null;
        string[] words=id.ToLowerInvariant().Split('-');
        for (int i=0;i<words.Length;i++) {
            if (i==0 && words[i]=="gpt") words[i]="GPT";
            else words[i]=Char.ToUpperInvariant(words[i][0])+words[i].Substring(1);
        }
        if (words.Length>=2 && words[0]=="GPT") return "GPT-"+String.Join(" ",words,1,words.Length-1);
        return String.Join(" ",words);
    }

    static double? Valid(double? value,double max) {
        return value>=0 && value<=max ? value : null;
    }

    static RadarData Build(Round round) {
        if (round==null || round.Rows==null || round.Rows.Length>512) return null;
        var groups=new Dictionary<string,RadarRow>(StringComparer.OrdinalIgnoreCase);
        var sums=new Dictionary<RadarRow,double>();
        foreach (Entry item in round.Rows) {
            if (item==null || !Valid(item.Score,150).HasValue || String.IsNullOrEmpty(item.Effort)) continue;
            int index=Array.FindIndex(Efforts,x=>String.Equals(x,item.Effort,StringComparison.OrdinalIgnoreCase));
            if (index<0) continue;
            string name=Label(item.Model);
            if (name==null) continue;
            RadarRow row;
            if (!groups.TryGetValue(item.Model,out row)) {
                if (groups.Count>=64) return null;
                row=new RadarRow { Name=name };
                groups.Add(item.Model,row);
                sums[row]=0;
            }
            if (row.Cells[index]!=null) return null;
            double raw=item.Score.Value, displayed;
            // Preserve the site's last decimal at rounding boundaries. Use raw scores for the mean.
            if (!Double.TryParse(item.Display,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out displayed) ||
                !(displayed>=0 && displayed<=150 && Math.Abs(displayed-raw)<=0.00500001)) displayed=raw;
            row.Cells[index]=new RadarValue {
                Score=displayed, Cost=Valid(item.Cost,1000000),
                Minutes=Valid(item.Seconds,31*86400)/60.0
            };
            sums[row]+=raw;
        }
        if (groups.Count==0) return null;
        var sorted=new List<RadarRow>(groups.Values);
        foreach (var row in sorted) {
            int count=0;
            foreach (var cell in row.Cells) if (cell!=null) count++;
            row.Average=sums[row]/count;
        }
        sorted.Sort(delegate(RadarRow a,RadarRow b) {
            int order=Nullable.Compare(b.Average,a.Average);
            return order!=0 ? order : String.CompareOrdinal(a.Name,b.Name);
        });
        var result=new RadarData { Rows=sorted.ToArray() };
        DateTimeOffset end;
        if (round.Period!=null && DateTimeOffset.TryParse(round.Period.End,CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal,out end))
            result.AsOfUtc=end.UtcDateTime;
        return result;
    }

    // Framework JSON readers can tolerate a missing closing brace or extra root.
    internal static bool Complete(string json) {
        if (json.Length<2 || json[0]!='{') return false;
        bool quoted=false;
        int depth=0;
        char[] stack=new char[24];
        for (int i=0;i<json.Length;i++) {
            char c=json[i];
            if (quoted && c=='\\') { i++; continue; }
            if (c=='"') quoted=!quoted;
            if (quoted) continue;
            if (c=='{' || c=='[') {
                if (depth==stack.Length) return false;
                stack[depth++]=c=='{' ? '}' : ']';
            } else if (c=='}' || c==']') {
                if (depth==0 || stack[--depth]!=c) return false;
                if (depth==0) return i==json.Length-1;
            }
        }
        return false;
    }

    public static RadarData Parse(string input) {
        string json=Extract(input);
        if (json==null) return null;
        var limits=new XmlDictionaryReaderQuotas { MaxDepth=24, MaxArrayLength=4096, MaxStringContentLength=65536 };
        try {
            json=json.Trim();
            if (!Complete(json)) return null;
            var serializer=new DataContractJsonSerializer(typeof(Overview));
            using (var reader=JsonReaderWriterFactory.CreateJsonReader(Encoding.UTF8.GetBytes(json),limits)) {
                var root=(Overview)serializer.ReadObject(reader);
                return root==null || !reader.EOF ? null : Build(root.Scores);
            }
        } catch (SerializationException) { return null; }
          catch (XmlException) { return null; }
          catch (FormatException) { return null; }
          catch (OverflowException) { return null; }
          catch (ArgumentException) { return null; }
    }
}
}

