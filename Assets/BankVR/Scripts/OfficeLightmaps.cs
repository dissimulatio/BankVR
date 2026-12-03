using System;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace BankVR
{
    [ExecuteAlways]
    public class OfficeLightmaps : MonoBehaviour
    {
        [Serializable] class Entry { public string name; public float scale,x,y; }
        [Serializable] class Layout { public Entry[] items; }

        void OnEnable() { Apply(); }
        public void Apply()
        {
            if(!gameObject.scene.IsValid() || !gameObject.scene.isLoaded) return;
            var baked=Resources.Load<Texture2D>("Lighting/OfficeLight");
            var map=Resources.Load<TextAsset>("Lighting/Bindings");
            if(baked==null || map==null)return;
            // Preserve a replacement bake produced with Unity's Lightmapper.
            var existing=LightmapSettings.lightmaps;
            if(existing.Any(m=>m!=null && m.lightmapColor!=null && m.lightmapColor!=baked))return;
            LightmapSettings.lightmapsMode=LightmapsMode.NonDirectional;
            LightmapSettings.lightmaps=new[]{new LightmapData{lightmapColor=baked}};
            var nodes=gameObject.scene.GetRootGameObjects().Where(g=>g.name.StartsWith("BV",StringComparison.Ordinal))
                .ToLookup(g=>g.name);
            foreach(var binding in JsonUtility.FromJson<Layout>(map.text).items)
                foreach(var go in nodes[binding.name])
                {
                    var renderer=go.GetComponent<MeshRenderer>();if(renderer==null)continue;
                    renderer.lightmapIndex=0;
                    renderer.lightmapScaleOffset=new Vector4(binding.scale,binding.scale,binding.x,binding.y);
                }
            RenderSettings.ambientMode=AmbientMode.Flat;
            RenderSettings.ambientLight=new Color(.62f,.66f,.68f);
        }
        void Start(){ Apply(); }
    }
}
