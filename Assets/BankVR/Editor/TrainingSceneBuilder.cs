using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
using UnityEditor.Build.Reporting;

namespace BankVR.Editor
{
    public static class TrainingSceneBuilder
    {
        public const string Root="Assets/BankVR/";
        public const string ScenePath=Root+"Scenes/BankInvestigation_Main.unity";
        [Serializable] class Slot { public string model; public float x,y,z,yaw,sx,sy,sz; }
        [Serializable] class Layout { public Slot[] slots; }

        [MenuItem("Tools/BankVR/Build Training Scene")]
        public static void Build()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Выйдите из режима Play.");
            var layout=JsonUtility.FromJson<Layout>(File.ReadAllText(Root+"Editor/OfficeLayout.json"));
            var prefabs=layout.slots.Select(s=>s.model).Distinct().ToDictionary(k=>k,
                k=>AssetDatabase.LoadAssetAtPath<GameObject>(Root+"Prefabs/"+k+".prefab"));
            if(prefabs.Values.Any(p=>p==null)) throw new FileNotFoundException("Отсутствует префаб из OfficeLayout.");
            Scene scene=SceneManager.GetSceneByPath(ScenePath);
            if(!scene.isLoaded || SceneManager.sceneCount!=1)
            {
                if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                    throw new OperationCanceledException("Переключение сцены отменено.");
                scene=File.Exists(ScenePath)?EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single):
                    EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            }
            SceneManager.SetActiveScene(scene);
            var roots=scene.GetRootGameObjects().ToLookup(o=>o.name);
            for(int i=0;i<layout.slots.Length;i++)
            {
                var s=layout.slots[i];string key="BV"+i.ToString("000")+"_"+s.model;
                var go=roots[key].SingleOrDefault();
                if(go==null)
                {
                    go=(GameObject)PrefabUtility.InstantiatePrefab(prefabs[s.model],scene);
                    go.name=key; Undo.RegisterCreatedObjectUndo(go,"Разместить "+s.model);
                }
                Undo.RecordObject(go.transform,"Обновить расположение");
                go.transform.SetPositionAndRotation(new Vector3(s.x,s.y,s.z),Quaternion.Euler(0,s.yaw,0));
                go.transform.localScale=new Vector3(s.sx,s.sy,s.sz);
                PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
            }
            var host=roots["BankVR.Terminal"].SingleOrDefault();
            if(host==null) {host=new GameObject("BankVR.Terminal"); Undo.RegisterCreatedObjectUndo(host,"Создать терминал");}
            var controller=host.GetComponent<BankComputerController>()??Undo.AddComponent<BankComputerController>(host);
            controller.interfaceFont=AssetDatabase.LoadAssetAtPath<Font>(Root+"Fonts/DejaVuSans.ttf");
            controller.rayMaterial=AssetDatabase.LoadAssetAtPath<Material>(Root+"Materials/QuestPointer.mat");
            int main=Array.FindIndex(layout.slots,s=>s.model=="Monitor");
            controller.monitor=scene.GetRootGameObjects().Single(go=>go.name=="BV"+main.ToString("000")+"_Monitor").transform;
            var lighting=host.GetComponent<OfficeLightmaps>()??Undo.AddComponent<OfficeLightmaps>(host);
            lighting.Apply();
            EditorUtility.SetDirty(controller);
            var builds=EditorBuildSettings.scenes.ToList();
            builds.RemoveAll(s=>s.path==ScenePath);builds.Insert(0,new EditorBuildSettingsScene(ScenePath,true));
            EditorBuildSettings.scenes=builds.ToArray();
            EditorSceneManager.MarkSceneDirty(scene);
            if(!EditorSceneManager.SaveScene(scene,ScenePath)) throw new IOException("Не удалось сохранить сцену.");
            ValidateScene();
            Debug.Log("BankVR: сцена подготовлена. Перейдите в Play для работы мышью.");
        }

        [MenuItem("Tools/BankVR/Validate Training Scene")]
        public static void ValidateScene()
        {
            Scene scene=SceneManager.GetSceneByPath(ScenePath);
            if(!scene.isLoaded) throw new InvalidOperationException("Откройте основную сцену.");
            var layout=JsonUtility.FromJson<Layout>(File.ReadAllText(Root+"Editor/OfficeLayout.json"));
            var names=scene.GetRootGameObjects().ToLookup(go=>go.name);
            for(var i=0;i<layout.slots.Length;i++)
            {
                var key="BV"+i.ToString("000")+"_"+layout.slots[i].model;
                var obj=names[key].Single();var mesh=obj.GetComponent<MeshFilter>().sharedMesh;
                var mats=obj.GetComponent<MeshRenderer>().sharedMaterials;
                var blocker = obj.GetComponent<MeshCollider>();
                if (blocker == null || blocker.sharedMesh != mesh || !blocker.enabled || blocker.isTrigger)
                    throw new InvalidDataException(key + " • проверьте коллайдер препятствия.");
                if(mesh==null || mesh.vertexCount<3 || mesh.uv2.Length!=mesh.vertexCount ||
                    mesh.subMeshCount!=mats.Length || mats.Any(m=>m==null || m.shader==null))
                    throw new InvalidDataException(key+" • проверьте сетку, UV2 и материалы.");
            }
            var terminal=names["BankVR.Terminal"].Single().GetComponent<BankComputerController>();
            if(terminal==null || terminal.interfaceFont==null || terminal.rayMaterial==null || terminal.monitor==null ||
                Resources.Load<Texture2D>("Lighting/OfficeLight")==null) throw new InvalidDataException("Ресурсы терминала.");
            foreach (var side in new[] { "Left", "Right" })
            {
                var model = Resources.Load<GameObject>("Controllers/TouchPlus" + side);
                if (model == null || model.GetComponent<MeshFilter>()?.sharedMesh == null ||
                    model.GetComponent<MeshRenderer>()?.sharedMaterial?.mainTexture == null ||
                    model.GetComponentInChildren<Collider>() != null)
                    throw new InvalidDataException("Проверьте модель Touch Plus " + side);
            }
            ScenarioData.FromDirectory(Path.Combine(Application.streamingAssetsPath, terminal.courseFolder));
            Debug.Log("BankVR: проверены "+layout.slots.Length+" размещений, материалы, UV2 и сценарий.");
        }

        [MenuItem("Tools/BankVR/Prepare Quest Build")]
        public static void PrepareQuest()
        {
            if(!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android,BuildTarget.Android))
                throw new InvalidOperationException("Установите Android Build Support, SDK, NDK и OpenJDK для этого Editor.");
            if(EditorUserBuildSettings.activeBuildTarget!=BuildTarget.Android)
                throw new InvalidOperationException("В Build Profiles переключите активную платформу на Android и повторите сборку.");
            Build();
            UnityEditor.XR.OpenXR.Features.FeatureHelpers.RefreshFeatures(BuildTargetGroup.Android);
            var xr=UnityEngine.XR.OpenXR.OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
            if(xr==null)throw new InvalidOperationException("Отсутствуют настройки Android OpenXR.");
            var profiles=new UnityEngine.XR.OpenXR.Features.OpenXRFeature[]{
                xr.GetFeature<UnityEngine.XR.OpenXR.Features.MetaQuestSupport.MetaQuestFeature>(),
                xr.GetFeature<UnityEngine.XR.OpenXR.Features.Interactions.MetaQuestTouchPlusControllerProfile>(),
                xr.GetFeature<UnityEngine.XR.OpenXR.Features.Interactions.OculusTouchControllerProfile>()
            };
            foreach(var feature in profiles){
                if(feature==null)throw new InvalidOperationException("Пакет OpenXR не создал профиль Quest.");
                feature.enabled=true;EditorUtility.SetDirty(feature);
            }
            EditorUtility.SetDirty(xr);AssetDatabase.SaveAssets();
#if UNITY_6000_0_OR_NEWER
            PlayerSettings.Android.applicationEntry=AndroidApplicationEntry.GameActivity;
#endif
            PlayerSettings.Android.targetArchitectures=AndroidArchitecture.ARM64;
            PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android,ScriptingImplementation.IL2CPP);
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android,false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android,new[]{GraphicsDeviceType.Vulkan});
            var issues=new List<UnityEngine.XR.OpenXR.Features.OpenXRFeature.ValidationRule>();
            UnityEditor.XR.OpenXR.OpenXRProjectValidation.GetCurrentValidationIssues(issues,BuildTargetGroup.Android);
            foreach(var issue in issues)Debug.LogWarning("BankVR XR validation: "+(issue.error?"ERROR ":"NOTE ")+issue.message);
            if(issues.Any(i=>i.error))throw new InvalidOperationException("Нужно исправить обязательные правила Android OpenXR.");
        }

        [MenuItem("Tools/BankVR/Build Quest APK")]
        public static void BuildQuest()
        {
            PrepareQuest();
            Directory.CreateDirectory("Builds");
            var report=BuildPipeline.BuildPlayer(new[]{ScenePath},"Builds/BankVR-Quest3.apk",BuildTarget.Android,BuildOptions.None);
            if(report.summary.result!=BuildResult.Succeeded) throw new InvalidOperationException("Ошибка сборки. См. Console и Editor.log.");
            Debug.Log("APK: "+Path.GetFullPath("Builds/BankVR-Quest3.apk"));
        }
    }
}
