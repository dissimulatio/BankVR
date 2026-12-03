using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace BankVR
{
    public sealed class CourseFiles : MonoBehaviour
    {
        public string Folder;
        readonly Dictionary<string,Texture2D> cache=new Dictionary<string,Texture2D>();
        readonly List<string> recent=new List<string>();
        readonly Dictionary<RawImage,string> loading=new Dictionary<RawImage,string>();
        string UriFor(string rel)
        {
            if(rel.Contains("..") || rel.Contains(":") || rel.StartsWith("/"))throw new ArgumentException("Путь ресурса");
            string url=Application.streamingAssetsPath+"/"+Folder+"/"+rel;
            return url.Contains("://")||url.StartsWith("jar:")?url:new Uri(url).AbsoluteUri;
        }
        public IEnumerator Read(string path,Action<string> result,Action<string> fail)
        {
            using(var r=UnityWebRequest.Get(UriFor(path)))
            {
                yield return r.SendWebRequest();
                if(r.result==UnityWebRequest.Result.Success)result(r.downloadHandler.text.TrimStart('\uFEFF'));else fail(path+" — "+r.error);
            }
        }
        public IEnumerator Load(Action<ScenarioData> done,Action<string> fail)
        {
            var d=new ScenarioData();string error=null;
            Action<string,string> parse=(key,s)=>{try{d.Files[key]=ScenarioData.Parse(s);}catch(Exception e){error=key+" — "+e.Message;}};
            yield return Read("Data/manifest.json",s=>parse("manifest",s),e=>error=e);
            if(error==null && d.Manifest?["files"] is JObject list)
                foreach(var f in list.Properties())
                {yield return Read((string)f.Value,s=>parse(f.Name,s),e=>error=e);if(error!=null)break;}
            if(error==null)yield return Read((string)d.Manifest["index"],s=>parse("index",s),e=>error=e);
            if(error==null)yield return Read("Law/catalog.json",s=>parse("lawCatalog",s),e=>error=e);
            if(error==null)try{d.Validate();}catch(Exception e){error=e.Message;}
            if(error==null)done(d);else fail(error);
        }
        public IEnumerator Picture(string path,RawImage target,Action<Texture2D> ready)
        {
            loading[target]=path;
            if(!cache.TryGetValue(path,out var texture))
            {
                using(var req=UnityWebRequestTexture.GetTexture(UriFor(path),true))
                {
                    yield return req.SendWebRequest();
                    if(!loading.TryGetValue(target,out string wanted) || wanted!=path)yield break;
                    if(!target || !target.gameObject.activeInHierarchy || req.result!=UnityWebRequest.Result.Success){loading.Remove(target);yield break;}
                    var decoded=DownloadHandlerTexture.GetContent(req);
                    if(cache.TryGetValue(path,out texture))Destroy(decoded);
                    else {cache[path]=texture=decoded; texture.wrapMode=TextureWrapMode.Clamp;}
                }
            }
            loading.Remove(target);
            if(!target || !target.gameObject.activeInHierarchy)yield break;
            recent.Remove(path);recent.Add(path);target.texture=texture;target.color=Color.white;ready?.Invoke(texture);
            var active=new HashSet<Texture>(GetComponentsInChildren<RawImage>(false).Select(x=>x.texture));
            long bytes=cache.Values.Sum(t=>(long)t.width*t.height*4);
            foreach(string k in recent.ToArray())
            {
                if(recent.Count<=6 && bytes<=48L*1024*1024)break;
                if(active.Contains(cache[k]))continue;
                bytes-=(long)cache[k].width*cache[k].height*4;
                Destroy(cache[k]);cache.Remove(k);recent.Remove(k);
            }
        }
        void OnDestroy(){foreach(var texture in cache.Values)Destroy(texture);}
    }
}
