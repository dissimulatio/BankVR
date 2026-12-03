using System;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json.Linq;
namespace BankVR
{
    public static class ScoreManager
    {
        public static bool Number(string raw,out decimal value) => decimal.TryParse((raw??"").Replace(" ","").Replace("\u00a0","").Replace("\u202f","").Replace(',','.'),NumberStyles.AllowDecimalPoint|NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out value);
        public static decimal Weight(ScenarioData d,string id)
        {
            var w=d.Scoring["fieldWeightsRational"][id];return (decimal)w[0]/(decimal)w[1];
        }
        public static decimal Fraction(ScenarioData d,string id,JToken value)
        {
            var a=d.Answers[id];var key=a["expected"];
            if((string)a["rule"]=="number")
                return value!=null && Number((string)value,out var n) && Math.Abs(n-(decimal)key)<=(decimal)a["tolerance"]?1:0;
            var expected=ScenarioData.Ids(key).ToArray();
            var chosen=ScenarioData.Ids(value).ToArray();
            if(chosen.Distinct().Count()!=chosen.Length || chosen.Any(x=>d.Fields[id]["options"][x]==null))return 0;
            switch((string)a["rule"])
            {
                case "multiple":return (decimal)Math.Max(0,chosen.Intersect(expected).Count()-chosen.Except(expected).Count())/expected.Length;
                case "order":return (decimal)expected.Where((x,i)=>i<chosen.Length && chosen[i]==x).Count()/expected.Length;
                default:return chosen.SequenceEqual(expected)?1:0;
            }
        }
        public static decimal Round(decimal x)=>Math.Round(x,0,MidpointRounding.AwayFromZero);
    }
}
