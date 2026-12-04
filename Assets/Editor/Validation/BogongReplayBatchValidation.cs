#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Newtonsoft.Json;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

/// <summary>Raw saved pose ownership, draw order and shrinking batches on real Unity meshes.</summary>
public static class BogongReplayBatchValidation
{
    private static readonly List<string> checks=new List<string>();
    private static void Check(bool value,string message){if(!value)throw new Exception(message);checks.Add(message);}
    private static T Field<T>(BogongSwarmRenderer value,string name)=>(T)typeof(BogongSwarmRenderer).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(value);
    private static bool Same(float a,float b)=>BitConverter.SingleToInt32Bits(a)==BitConverter.SingleToInt32Bits(b);
    private static bool Same(Vector3 a,Vector3 b)=>Same(a.x,b.x)&&Same(a.y,b.y)&&Same(a.z,b.z);
    private static void Verify(BogongSwarmRenderer renderer,string shape,IReadOnlyList<BogongSwarmRenderer.RecordedPose> source)
    {
        int count=0;
        if(shape=="Moth")
        {
            var vertices=Field<BogongMothMesh.PoseVertex[]>(renderer,"poses");
            foreach(var pose in source)
            {
                if(!pose.visible)continue;
                bool exact=true;
                for(int i=0;i<BogongMothMesh.VerticesPerAgent;i++)
                {
                    var vertex=vertices[count*BogongMothMesh.VerticesPerAgent+i];
                    exact&=Same(vertex.center,pose.position)&&Same(vertex.rotation.x,pose.rotation.x)&&Same(vertex.rotation.y,pose.rotation.y)&&
                        Same(vertex.rotation.z,pose.rotation.z)&&Same(vertex.rotation.w,pose.rotation.w)&&Same(vertex.phase.x,pose.phase)&&Same(vertex.phase.y,1);
                }
                Check(exact,"Moth raw center/quaternion/phase bits and source row order survive for row"+count);count++;
            }
            var mesh=renderer.GetComponent<MeshFilter>().sharedMesh;
            Check(mesh.GetSubMesh(0).indexCount==count*BogongMothMesh.IndicesPerAgent,"Moth submesh draws only the active prefix");
            Check(renderer.UploadedVertexCount==count*BogongMothMesh.VerticesPerAgent,"Moth upload count excludes unused capacity");
        }
        else
        {
            var centers=Field<Vector3[]>(renderer,"centers");var phases=Field<Vector2[]>(renderer,"phases");
            for(int row=0;row<source.Count;row++)
            {
                var pose=source[row];bool exact=true;
                for(int i=0;i<4;i++)exact&=Same(centers[row*4+i],pose.position)&&Same(phases[row*4+i].x,pose.phase)&&Same(phases[row*4+i].y,pose.visible?1:0);
                Check(exact,"Dot raw center/phase/visibility bits and source row order survive for row"+row);
                if(pose.visible)count++;
            }
            bool cleared=true;
            for(int i=source.Count*4;i<phases.Length;i++)cleared&=Same(phases[i].y,0)&&Same(centers[i],Vector3.zero);
            Check(cleared,"Dot unused capacity contains no stale visible tail");
        }
        Check(renderer.ActiveAgentCount==count,"Active count agrees with recorded visibility");
        Check(renderer.GetComponent<Renderer>().enabled==(count>0),"Empty/invisible batches do not render stale geometry");
    }
    public static void Run()
    {
        if(!File.Exists(Path.Combine(Application.dataPath,"../KANNADI_VALIDATION_COPY"))||EditorApplication.isPlaying)
            throw new Exception("Use a marked disposable project outside Play mode.");
        string output=Path.GetFullPath(Path.Combine(Application.dataPath,"../bogong-replay-batch-validation"));Directory.CreateDirectory(output);
        checks.Clear();string failure=null;var roots=new List<GameObject>();
        try
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var first=new BogongSwarmRenderer.RecordedPose(new Vector3(7.853338f,-0f,-123.45679f),new Quaternion(.000001f,0,0,.99999994f),.17000002f,true);
            var hidden=new BogongSwarmRenderer.RecordedPose(new Vector3(200,300,400),Quaternion.identity,.61f,false);
            var last=new BogongSwarmRenderer.RecordedPose(new Vector3(-11.000001f,13.23f,4.987654f),Quaternion.Euler(12,34,56),.93f,true);
            foreach(string shape in new[]{"Moth","Dot"})
            {
                var host=new GameObject("Recorded "+shape);roots.Add(host);
                host.transform.SetPositionAndRotation(new Vector3(1000,-500,23),Quaternion.Euler(35,47,91));host.transform.localScale=Vector3.one*.0001f;
                var renderer=host.AddComponent<BogongSwarmRenderer>();renderer.ConfigureRecorded(new BogongVisualConfig{shape=shape},100);
                Verify(renderer,shape,Array.Empty<BogongSwarmRenderer.RecordedPose>());
                var rows=new List<BogongSwarmRenderer.RecordedPose>{first,hidden,last};
                renderer.SetRecordedFrame(4.125f,rows);Verify(renderer,shape,rows);
                rows[0]=last;renderer.RefreshCenters();
                Verify(renderer,shape,new[]{first,hidden,last});
                Check(Same(renderer.AnimationClock,4.125f)&&Same(renderer.AnimationPhase(0),first.phase),"Frame clock and per-row phases are owned exact values");
                rows.Clear();for(int i=0;i<64;i++)rows.Add(new BogongSwarmRenderer.RecordedPose(new Vector3(i+.12345679f,i*.3f,-i),first.rotation,i/100f,true));
                renderer.SetRecordedFrame(8.25f,rows);Verify(renderer,shape,rows);
                renderer.SetRecordedFrame(9.5f,new[]{last});Verify(renderer,shape,new[]{last});
                Check(renderer.AgentCount==1,"Shrinking a grown batch updates the recorded population count");
                var material=renderer.GetComponent<Renderer>().sharedMaterial;
                Check(Same(material.GetFloat("_ManualAnimation"),1)&&Same(material.GetFloat("_AnimationTime"),9.5f),"Material uses the exact recorded shader clock");
                renderer.SetRecordedFrame(11,Array.Empty<BogongSwarmRenderer.RecordedPose>());Verify(renderer,shape,Array.Empty<BogongSwarmRenderer.RecordedPose>());
                Check(renderer.UploadedVertexCount==0&&renderer.AgentCount==0,"Empty frame clears reported draw/upload counts");
                renderer.SetRecordedFrame(12,new[]{first,last});Verify(renderer,shape,new[]{first,last});
            }
            var agent = new GameObject("Recorded source moth");
            var sourceHost = new GameObject("Acquisition swarm");
            roots.Add(agent); roots.Add(sourceHost);
            agent.transform.rotation = Quaternion.Euler(23.125f, -64.25f, 90.75f);
            var expectedRotation = agent.transform.rotation;
            var swarm = sourceHost.AddComponent<BogongSwarmRenderer>();
            swarm.Configure(new[] { agent }, new BogongVisualConfig { shape = "Moth" });
            var snapshot = new RecordedAnimationSnapshot();
            new RecordedAnimationCapture(agent).CaptureSnapshot(snapshot, swarm, 0);
            using (var bytes = new MemoryStream())
            using (var writer = new BinaryWriter(bytes))
            using (var reader = new BinaryReader(bytes))
            {
                snapshot.WritePacked(writer);
                writer.Flush();
                bytes.Position = 0;
                var decode = typeof(PopulationRecording).GetMethod("ReadAnimation", BindingFlags.Static | BindingFlags.NonPublic);
                string json = (string)decode.Invoke(null, new object[] { reader });
                var procedural = JsonConvert.DeserializeObject<RecordedAnimationState>(json).procedural;
                var raw = procedural.rotation;
                Check(raw.Length == 4 && Same(expectedRotation.x, raw[0]) && Same(expectedRotation.y, raw[1]) &&
                      Same(expectedRotation.z, raw[2]) && Same(expectedRotation.w, raw[3]),
                      "Live moth shader quaternion survives the production packed writer and reader bit for bit");
                Check(Same(procedural.phase, swarm.AnimationPhase(0)) && Same(procedural.time, swarm.AnimationClock),
                      "Packed moth clock and per-agent phase survive the same round trip");
            }
            var live=new GameObject("Acquisition clock");roots.Add(live);
            var native=live.AddComponent<BogongSwarmRenderer>();native.Configure(new[]{live},new BogongVisualConfig{shape="Dot"});
            Check(Same(native.AnimationClock,Time.timeSinceLevelLoad),"Acquisition evidence uses the installed camera shader clock domain");
            native.SetRecordedAnimation(1.125f,.3f);native.RefreshCenters();
            Check(Same(native.AnimationClock,1.125f)&&Same(native.AnimationPhase(0),.3f),"Existing single-agent procedural replay API remains compatible");
        }
        catch(Exception error){failure=error.ToString();}
        finally{foreach(var root in roots)if(root!=null)Object.DestroyImmediate(root);}
        File.WriteAllText(Path.Combine(output,"results.json"),JsonConvert.SerializeObject(new{unity=Application.unityVersion,checks=checks.Count,failure,assertions=checks},Formatting.Indented));
        Debug.Log("BOGONG_REPLAY_BATCH_VALIDATION "+(failure??"PASS "+checks.Count));EditorApplication.Exit(failure==null?0:1);
    }
}
#endif
