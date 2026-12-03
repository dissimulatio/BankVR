using UnityEngine;
using System.Collections.Generic;

namespace BankVR
{
    public class AudioManager : MonoBehaviour
    {
        static AudioManager current;
        AudioSource effects;
        readonly Dictionary<string,AudioClip> clips=new Dictionary<string,AudioClip>();
        void Awake()
        {
            current=this;effects=gameObject.AddComponent<AudioSource>();effects.playOnAwake=false;effects.volume=.32f;
            foreach(var clip in Resources.LoadAll<AudioClip>("Sound")) clips[clip.name]=clip;
            var room=gameObject.AddComponent<AudioSource>();room.clip=clips["Office"];room.volume=.11f;room.loop=true;room.spatialBlend=0;
            room.Play();
        }
        public static void Play(string cue)
        {
            if(current!=null && current.clips.TryGetValue(cue,out var clip))current.effects.PlayOneShot(clip);
        }
        void OnDestroy(){if(current==this)current=null;}
    }
}
