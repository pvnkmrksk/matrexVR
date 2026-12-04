using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace ConfigurationUI
{
    /// <summary>Hardware choices live in the same reversible system JSON as the renderer and tracker inputs.</summary>
    public static class DesktopApparatusProfile
    {
        public const string MarkerName="apparatusConfiguration";
        public const string FaceLetters="DRBLFU";
        public const int MaximumRigCount=16;
        public static IEnumerable<JObject> Rigs(JToken root) => (root?["configs"] as JArray??new JArray()).OfType<JObject>();
        private static JObject Profile(JToken root) => (root as JObject)?[MarkerName] as JObject;
        public static bool IsConfigured(JToken root) => Integer(Profile(root)?["version"],0)==1&&Flag(Profile(root)?["configured"]);
        public static string Presentation(JToken root)
        {
            string saved=(string)Profile(root)?["presentation"];
            if(saved=="led"||saved=="desktop"||saved=="monitors")return saved;
            return Rigs(root).Any()&&Rigs(root).All(r=>Flag(r["desktopPreview"]))?"desktop":"led";
        }
        public static int OutputDisplay(JToken root,JObject rig,int? fallback=null) => Integer(rig?["targetDisplay"],fallback??Integer(root?["targetDisplay"],1));
        public static int MonitorCount(JToken root,int? fallbackDisplay=null) => Math.Max(1,Integer(Profile(root)?["monitorCount"],Rigs(root).Select(r=>OutputDisplay(root,r,fallbackDisplay)+1).DefaultIfEmpty(1).Max()));
        public const string LaunchInstalledKey="launchInstalledTrackers";
        public static bool LaunchInstalledWithStart(JToken root) =>
            Flag(Profile(root)?[LaunchInstalledKey]??Profile(root)?["launchBundledTrackers"]);
        public static bool ShouldPrepareCompanions(JToken root) => IsConfigured(root)&&LaunchInstalledWithStart(root);
        public static bool LocalNativeTracker(JObject rig)
        {
            if(rig==null||!LocalAddress((string)rig["zmqAddress"]))return false;
            string mode=(rig["closedLoopMode"]?.ToString()??"").ToLowerInvariant();
            return mode=="rekkefly"||mode=="hejjetrac"||mode=="hejjétrac"||mode=="hejjetrak"||mode=="3"||mode=="4";
        }
        private static string Endpoint(JObject rig)
        {
            string host=((string)rig["zmqAddress"]??"").Trim();
            return (LocalAddress(host)?"localhost":host)+":"+Integer(rig["zmqPort"],0);
        }
        public static List<string> SharedInputWarnings(JToken root) => Rigs(root).GroupBy(Endpoint,StringComparer.OrdinalIgnoreCase).Where(g=>g.Count()>1)
            .Select(g=>"Shared input: "+string.Join(", ",g.Select(r=>(string)r["vrId"]))+" subscribe to "+g.Key+". Verify that sharing one publisher and its input contract is intentional.").ToList();
        public static bool LocalAddress(string address)
        {
            string host=(address??"localhost").Trim().Trim('[',']').ToLowerInvariant();
            return host=="localhost"||host=="127.0.0.1"||host=="::1";
        }
        public static JObject Marker(JObject root)
        {
            if(!(root[MarkerName] is JObject marker)){marker=new JObject();root[MarkerName]=marker;}
            return marker;
        }
        public static void Begin(JObject root,string presentation,bool fromDemo,int? fallbackDisplay=null)
        {
            if(presentation!="led"&&presentation!="desktop"&&presentation!="monitors")throw new ArgumentException("Choose LED panels or desktop preview.");
            var marker=Marker(root);marker["version"]=1;marker["configured"]=false;marker["presentation"]=presentation;
            if(marker["monitorCount"]==null)marker["monitorCount"]=Math.Max(1,Rigs(root).Select(r=>OutputDisplay(root,r,fallbackDisplay)+1).DefaultIfEmpty(1).Max());
            if(marker[LaunchInstalledKey]==null)marker[LaunchInstalledKey]=marker["launchBundledTrackers"]?.DeepClone()??new JValue(fromDemo);
            root.Remove("desktopQuickStart");
            if(presentation=="monitors"){SetPresentation(root,presentation);return;}
            foreach(var rig in Rigs(root))
            {
                rig["desktopPreview"]=presentation=="desktop";
                if(!fromDemo)continue;
                if(presentation=="led")
                {
                    rig["displayOrder"]="DRBLFU";rig["ledPanelWidth"]=128;rig["ledPanelHeight"]=128;
                    rig["startRow"]=0;rig["startCol"]=0;
                    if(rig["manualControls"] is JObject manual)manual["enabled"]=false;
                }
                else rig["displayOrder"]="F";
            }
        }
        public static void Complete(JObject root,int? fallbackDisplay=null)
        {
            var errors=Validate(root,fallbackDisplay);
            if(errors.Count>0)throw new ArgumentException(string.Join("\n",errors));
            var marker=Marker(root);marker["version"]=1;marker["configured"]=true;marker["presentation"]=Presentation(root);
            if(marker["monitorCount"]==null)marker["monitorCount"]=MonitorCount(root,fallbackDisplay);
            if(marker[LaunchInstalledKey]==null)marker[LaunchInstalledKey]=marker["launchBundledTrackers"]?.DeepClone()??new JValue(false);
            root.Remove("desktopQuickStart");
        }
        public static void ResizeRigs(JObject root,int count,int? fallbackDisplay=null)
        {
            if(count<1||count>MaximumRigCount)throw new ArgumentException("Use 1–"+MaximumRigCount+" VRs; runtime layer availability is also checked before Start.");
            if(!(root["configs"] is JArray rigs)){rigs=new JArray();root["configs"]=rigs;}
            while(rigs.Count>count)rigs.RemoveAt(rigs.Count-1);
            while(rigs.Count<count)
            {
                var rig=rigs.OfType<JObject>().LastOrDefault()?.DeepClone() as JObject??NewRig();
                int id=1;while(rigs.OfType<JObject>().Any(r=>(string)r["vrId"]=="VR"+id))id++;
                rig["vrId"]="VR"+id;
                // Camera calibration belongs to an individual rig. Existing rigs are
                // untouched; a new rig must not silently reuse its neighbour's file.
                rig.Remove("tracker");
                var ports=new HashSet<int>(rigs.OfType<JObject>().Select(r=>Integer(r["zmqPort"],9871)));
                int port=9871;while(port<=65535&&ports.Contains(port))port++;
                if(port>65535)throw new ArgumentException("No unused local tracker port is available.");
                rig["zmqPort"]=port;
                int display=OutputDisplay(root,rig,fallbackDisplay);
                int height=PanelHeight(rig);
                int edge=rigs.OfType<JObject>().Where(r=>OutputDisplay(root,r,fallbackDisplay)==display)
                    .Select(r=>(Integer(r["startRow"],0)+RowsOccupied(r))*PanelHeight(r)).DefaultIfEmpty(0).Max();
                rig["startRow"]=(int)Math.Ceiling((double)edge/height);
                rig["startCol"]=0;
                if(Presentation(root)=="monitors")rig.Remove("monitorLayout");
                rigs.Add(rig);
                if(Presentation(root)=="monitors")MonitorCalibrationProfile.Ensure(root,rig);
            }
        }
        private static int PanelHeight(JObject rig) => Math.Max(1,Integer(rig["ledPanelHeight"],128));
        private static int RowsOccupied(JObject rig) =>
            rig["horizontal"]==null||Flag(rig["horizontal"])?1:Math.Max(1,Order(rig).Length);

        public static void StackRows(JObject root,int? fallbackDisplay=null)
        {
            foreach(var display in Rigs(root).GroupBy(r=>OutputDisplay(root,r,fallbackDisplay)))
            {
                int edge=0;
                foreach(var rig in display)
                {
                    int height=PanelHeight(rig);
                    int row=(int)Math.Ceiling((double)edge/height);
                    rig["startRow"]=row;rig["startCol"]=0;
                    edge=(row+RowsOccupied(rig))*height;
                }
            }
        }

        private static JObject NewRig() => new JObject { ["vrId"]="VR1",["speciesName"]="",["closedLoopMode"]="Rekkefly",["desktopPreview"]=false,["displayOrder"]="DRBLFU",["ledPanelWidth"]=128,["ledPanelHeight"]=128,["startRow"]=0,["startCol"]=0,["horizontal"]=true,["zmqAddress"]="127.0.0.1",["zmqPort"]=9871,["targetDisplay"]=0,["sphereDiameter"]=2.6 };
        public static string Order(JObject rig) => rig?["displayOrder"]?.ToString()??"";
        public static void SetOrder(JObject rig,string order)
        {
            string text=(order??"").Trim().ToUpperInvariant();
            if(text.Length<1||text.Length>6||text.Any(c=>FaceLetters.IndexOf(c)<0)||text.Distinct().Count()!=text.Length)
                throw new ArgumentException("Panel order uses each D/R/B/L/F/U at most once, with at least one face.");
            rig["displayOrder"]=text;
        }
        public static string FaceName(char face)
        {
            switch(face){case 'D':return "Down";case 'R':return "Right";case 'B':return "Back";case 'L':return "Left";case 'F':return "Front";case 'U':return "Up";default:return "Unknown";}
        }
        public static void SetMovement(JObject root,string mode)
        {
            if(mode!="walking"&&mode!="flying")throw new ArgumentException("Choose walking or flying.");
            foreach(var rig in Rigs(root))rig["closedLoopMode"]=mode=="walking"?"Hejjetrac":"Rekkefly";
        }
        public static void SetPresentation(JObject root,string presentation)
        {
            if(presentation!="led"&&presentation!="desktop"&&presentation!="monitors")throw new ArgumentException("Choose LED panels or desktop preview.");
            string previous=Presentation(root);
            if(presentation=="monitors") {
                if(previous=="led")Marker(root)["ledFaceOrders"]=new JArray(Rigs(root).Select(r=>Order(r)));
                foreach(var rig in Rigs(root)){MonitorCalibrationProfile.Ensure(root,rig);rig["desktopPreview"]=false;}
                Marker(root)["presentation"]=presentation;return;
            }
            foreach(var rig in Rigs(root))if(MonitorCalibrationProfile.Layout(rig)!=null)MonitorCalibrationProfile.Layout(rig)["enabled"]=false;
            if(previous==presentation&&Rigs(root).All(rig=>Flag(rig["desktopPreview"])==(presentation=="desktop")&&(presentation!="desktop"||Order(rig)=="F")))return;
            var marker=Marker(root);
            var remembered=marker["ledFaceOrders"] as JArray;
            if(remembered==null){remembered=new JArray();marker["ledFaceOrders"]=remembered;}
            var rigs=Rigs(root).ToList();
            for(int i=0;i<rigs.Count;i++)
            {
                var rig=rigs[i];
                while(remembered.Count<=i)remembered.Add(JValue.CreateNull());
                if(presentation=="desktop")
                {
                    if(previous!="desktop")remembered[i]=Order(rig);
                    rig["displayOrder"]="F";
                }
                else if((previous=="desktop"||previous=="monitors") && remembered[i].Type==JTokenType.String)
                    rig["displayOrder"]=remembered[i].ToString();
                rig["desktopPreview"]=presentation=="desktop";
            }
            marker["presentation"]=presentation;
        }
        public static List<string> Validate(JToken root,int? fallbackDisplay=null)
        {
            var errors=new List<string>();var rigs=Rigs(root).ToList();
            if(!(root?["configs"] is JArray array)||rigs.Count!=array.Count||rigs.Count<1||rigs.Count>MaximumRigCount)
                errors.Add("Configure 1–"+MaximumRigCount+" valid VR entries.");
            var ids=new HashSet<string>(StringComparer.Ordinal);
            foreach(var rig in rigs)
            {
                string id=(string)rig["vrId"]??"";
                if(!System.Text.RegularExpressions.Regex.IsMatch(id,@"^VR([1-9]|1[0-6])$")||!ids.Add(id))errors.Add("Each rig needs a unique ID from VR1 through VR16.");
                string order=Order(rig);
                if(order.Length<1||order.Length>6||order.Any(c=>FaceLetters.IndexOf(c)<0)||order.Distinct().Count()!=order.Length)errors.Add(id+": use unique D/R/B/L/F/U face letters.");
                if(Flag(rig["desktopPreview"])&&order.Length!=1)errors.Add(id+": desktop preview uses one face per display.");
                if(Integer(rig["ledPanelWidth"],0)<=0||Integer(rig["ledPanelHeight"],0)<=0)errors.Add(id+": panel pixel dimensions must be positive.");
                if(Integer(rig["startRow"],-1)<0||Integer(rig["startCol"],-1)<0)errors.Add(id+": panel row and column must be zero or greater.");
                int display=OutputDisplay(root,rig,fallbackDisplay);
                if(display<0)errors.Add(id+": choose an output display index of zero or greater.");
                else if(display>=MonitorCount(root,fallbackDisplay))errors.Add(id+": output display "+(display+1)+" exceeds the configured display count "+MonitorCount(root,fallbackDisplay)+".");
                int port=Integer(rig["zmqPort"],0);string host=((string)rig["zmqAddress"]??"").Trim();
                if(string.IsNullOrEmpty(host)||port<1||port>65535)errors.Add(id+": enter a host and a tracker port from 1–65535.");

            }
            if(LaunchInstalledWithStart(root))
                foreach(var group in rigs.Where(rig=>LocalNativeTracker(rig)&&!string.IsNullOrWhiteSpace((string)rig["tracker"]?["configFile"]))
                    .GroupBy(Endpoint,StringComparer.OrdinalIgnoreCase))
                    if(group.Count()>1)errors.Add("Multiple local trackers would bind the same tracker endpoint "+group.Key+". Use separate ports or disable automatic launch to share an independent publisher.");
            foreach(var group in rigs.Where(r=>Flag(r["desktopPreview"])).GroupBy(r=>OutputDisplay(root,r,fallbackDisplay)))
                if(group.Count()>1)errors.Add("Desktop preview rigs need separate output displays; multiple full-screen views cannot share display "+(group.Key+1)+".");
            if(Presentation(root)=="monitors")errors.AddRange(MonitorCalibrationProfile.Validate(root,fallbackDisplay));
            return errors;
        }
        public static int Integer(JToken token,int fallback)
        {return int.TryParse(token?.ToString(),NumberStyles.Integer,CultureInfo.InvariantCulture,out int value)?value:fallback;}
        public static bool Flag(JToken token) => token?.Type==JTokenType.Boolean&&(bool)token;
    }
}
