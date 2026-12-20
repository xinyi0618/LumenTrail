using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

namespace LumenTrail.EditorTools
{
    /// <summary>
    /// 生成真实的 AudioMixer 资产：Master（根）/ BGM / SFX 三个组，
    /// 并把三组的 Volume 暴露成 MasterVolume / BgmVolume / SfxVolume。
    /// Unity 没有公开的运行时创建 API，这里通过反射调用 UnityEditor.Audio.AudioMixerController
    /// 的编辑器方法（方法均为 public，类型为 internal）。
    /// </summary>
    public static class AudioMixerSetup
    {
        const string Folder = "Assets/LumenTrail/Resources/Audio";
        const string MixerPath = Folder + "/LumenTrailMixer.mixer";

        [MenuItem("Tools/LumenTrail/生成 AudioMixer")]
        public static void Run() { Build(); }

        public static void Build()
        {
            if (!AssetDatabase.IsValidFolder("Assets/LumenTrail/Resources"))
                AssetDatabase.CreateFolder("Assets/LumenTrail", "Resources");
            if (!AssetDatabase.IsValidFolder(Folder))
                AssetDatabase.CreateFolder("Assets/LumenTrail/Resources", "Audio");

            if (AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath) != null)
                AssetDatabase.DeleteAsset(MixerPath);

            var ctrlType = AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("UnityEditor.Audio.AudioMixerController")).FirstOrDefault(t => t != null);
            if (ctrlType == null) { Debug.LogError("[AudioMixerSetup] 找不到 AudioMixerController 类型"); return; }

            var create = ctrlType.GetMethod("CreateMixerControllerAtPath", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            var mixer = create.Invoke(null, new object[] { MixerPath }) as AudioMixer;
            if (mixer == null) { Debug.LogError("[AudioMixerSetup] CreateMixerControllerAtPath 失败"); return; }

            var masterProp = ctrlType.GetProperty("masterGroup", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            var master = masterProp.GetValue(mixer);
            var createNewGroup = ctrlType.GetMethod("CreateNewGroup", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            var addChild = ctrlType.GetMethod("AddChildToParent", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            var addToView = ctrlType.GetMethod("AddGroupToCurrentView", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);

            var bgm = createNewGroup.Invoke(mixer, new object[] { "BGM", false });
            addChild.Invoke(mixer, new object[] { bgm, master });

            var sfx = createNewGroup.Invoke(mixer, new object[] { "SFX", false });
            addChild.Invoke(mixer, new object[] { sfx, master });

            ExposeVolume(ctrlType, mixer, master, "MasterVolume");
            ExposeVolume(ctrlType, mixer, bgm, "BgmVolume");
            ExposeVolume(ctrlType, mixer, sfx, "SfxVolume");

            EditorUtility.SetDirty(mixer);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            var names = new List<string>();
            foreach (var g in mixer.FindMatchingGroups("")) names.Add(g.name);
            Debug.Log("[AudioMixerSetup] 生成完成: " + MixerPath + "  组=[" + string.Join(",", names.ToArray()) + "]");
        }

        static void ExposeVolume(Type ctrlType, AudioMixer mixer, object group, string exposedName)
        {
            var groupType = group.GetType();
            var getGuid = groupType.GetMethod("GetGUIDForVolume", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            var guid = getGuid.Invoke(group, null);

            var exposedProp = ctrlType.GetProperty("exposedParameters", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (exposedProp == null) { Debug.LogError("[AudioMixerSetup] exposedParameters 属性不存在"); return; }

            var cur = exposedProp.GetValue(mixer) as Array;
            var elem = exposedProp.PropertyType.GetElementType();
            if (elem == null) { Debug.LogError("[AudioMixerSetup] 取不到 ExposedAudioParameter 类型"); return; }

            var list = new List<object>();
            if (cur != null) foreach (var item in cur) list.Add(item);

            var p = Activator.CreateInstance(elem);
            var fGuid = elem.GetField("guid", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            var fName = elem.GetField("name", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (fGuid == null || fName == null) { Debug.LogError("[AudioMixerSetup] ExposedAudioParameter 字段缺失"); return; }
            fGuid.SetValue(p, guid);
            fName.SetValue(p, exposedName);
            list.Add(p);

            var arr = Array.CreateInstance(elem, list.Count);
            for (var i = 0; i < list.Count; i++) arr.SetValue(list[i], i);
            exposedProp.SetValue(mixer, arr);
        }
    }
}
