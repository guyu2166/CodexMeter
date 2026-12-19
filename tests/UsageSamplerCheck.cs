using System;
using System.Threading;
using LocalQuota;
internal static class UsageSamplerCheck {
    static int checks;
    static void Check(bool ok){if(!ok)throw new Exception("Sampler check "+checks);checks++;}
    static void Drain(UsageSampler s,Appearance p,long ms,DateTime now){
        for(int i=0;i<200&&s.Busy;i++){Thread.Sleep(5);s.Step(p,ms,now);}
        Check(!s.Busy);
    }
    static void Main(){
        var p=new Appearance();
        int calls=0;UsageReader previous=null;
        DateTime now=new DateTime(2026,10,14,23,59,35);
        using(var s=new UsageSampler((r,t,c)=>{
            int n=Interlocked.Increment(ref calls);
            if(n==1)previous=r;
            if(previous!=r||n==3)throw new Exception();
            var w=new UsageWeek{FirstDay=t.Date.AddDays(-6)};
            w.Tasks[6,t.Hour]=1;w.Tokens[6,t.Hour]=123456;
            return w;
        })){
            Check(!p.Week&&!s.Step(p,0,now)&&!s.Busy&&calls==0);
            Check(p.Apply(78)&&Appearance.Decode(p.Encode()).Week);
            s.Step(p,0,now);Drain(s,p,0,now);
            Check(calls==1&&p.WeekData.Tasks[6,23]==1&&!p.Encode().Contains("123456"));
            Check(!s.Step(p,12000,now)&&calls==1);
            now=now.AddSeconds(30);
            s.Step(p,30000,now);Drain(s,p,30000,now);
            Check(calls==2&&p.WeekData.Tokens[6,0]>0);
            s.Step(p,30001,now,true);Drain(s,p,30001,now);
            Check(calls==3&&p.WeekStatus.Length>0&&p.WeekData!=null);
            s.Step(p,90002,now);Drain(s,p,90002,now);
            Check(calls==4&&p.WeekStatus==""&&p.Apply(78));
            s.Step(p,95000,now);Check(!s.Busy&&p.WeekData==null&&p.WeekStatus==null);
        }
        Console.WriteLine("Usage sampler checks: "+checks+" passed");
    }
}
