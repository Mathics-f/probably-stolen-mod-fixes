using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using HarmonyLib;
using UnityEngine;
using IODirectory = System.IO.Directory;
using IOFile = System.IO.File;
using IOPath = System.IO.Path;

[assembly: AssemblyTitle("WaterTowerFixHub")]
[assembly: AssemblyDescription("制毒机和水塔修复补丁 - in-game local override installer")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace WaterTowerFixHub
{
    public class FixHubMod : IMod
    {
        public void Init(ModManifest manifest)
        {
            FixHubRuntime.Initialize();
        }

        public void OnEnable()
        {
            FixHubRuntime.Enable();
        }

        public void OnDisable()
        {
            FixHubRuntime.Disable();
        }
    }

    [HarmonyPatch(typeof(ModConfigWindow), nameof(ModConfigWindow.Open))]
    internal static class ModConfigWindowOpenPatch
    {
        private static bool Prefix(LoadedMod mod, ref CustomUIWindow __result)
        {
            if (mod == null || mod.Manifest == null || mod.Manifest.ID != FixHubRuntime.ModId)
                return true;
            __result = FixHubRuntime.Open(mod);
            return false;
        }
    }

    internal static class FixHubRuntime
    {
        public const string ModId = "watertower_fixhub";
        private const string HarmonyId = "mathics.watertower_fixhub";
        private const string Title = "制毒机和水塔修复补丁";

        private static readonly Color Neutral = new Color(0.86f, 0.86f, 0.86f, 1f);
        private static readonly Color Good = new Color(0.55f, 0.92f, 0.58f, 1f);
        private static readonly Color Warn = new Color(1.0f, 0.82f, 0.42f, 1f);
        private static readonly Color Bad = new Color(1.0f, 0.48f, 0.48f, 1f);

        private sealed class ResourceSpec
        {
            public readonly string RelativePath;

            public ResourceSpec(string relativePath)
            {
                RelativePath = relativePath;
            }
        }

        private sealed class TargetDef
        {
            public readonly string Key;
            public readonly string Id;
            public readonly string DisplayName;
            public readonly string FolderName;
            public readonly string DllName;
            public readonly string PayloadFolder;
            public readonly ResourceSpec[] Resources;

            public TargetDef(string key, string id, string displayName, string folderName, string dllName, string payloadFolder, ResourceSpec[] resources)
            {
                Key = key;
                Id = id;
                DisplayName = displayName;
                FolderName = folderName;
                DllName = dllName;
                PayloadFolder = payloadFolder;
                Resources = resources;
            }
        }

        private sealed class TargetStatus
        {
            public string Label = "";
            public string Hint = "";
            public string ActionLabel = "安装修复版";
            public Color Color = Neutral;
            public bool CanInstall = true;
            public string Dir = "";
        }

        private sealed class InstallResult
        {
            public readonly bool Ok;
            public readonly string Message;

            public InstallResult(bool ok, string message)
            {
                Ok = ok;
                Message = message;
            }
        }

        private static readonly TargetDef[] TargetDefs = new TargetDef[]
        {
            new TargetDef(
                "watertower", "watertower", "水塔 WaterTower", "watertower-local", "WaterTower.dll", "watertower",
                new ResourceSpec[]
                {
                    new ResourceSpec("WaterTower.dll"),
                    new ResourceSpec("manifest.xml"),
                    new ResourceSpec("Localization/en.csv"),
                    new ResourceSpec("Localization/zh.csv")
                }),
            new TargetDef(
                "dreamdust", "dream_dust_automation", "全自动制毒机 DreamDust", "dreamdust-automation-local", "DreamDustAutomation.dll", "dreamdust",
                new ResourceSpec[]
                {
                    new ResourceSpec("DreamDustAutomation.dll"),
                    new ResourceSpec("manifest.xml"),
                    new ResourceSpec("Localization/en.csv"),
                    new ResourceSpec("Localization/zh.csv"),
                    new ResourceSpec("Textures/Items/synthesizer.png")
                })
        };

        private static ConfigEntry<bool> _showPaths;
        private static CustomUIWindow _window;
        private static Harmony _harmony;
        private static string _lastBackup = "";

        public static void Initialize()
        {
            try
            {
                ModConfig config = ModConfig.For(ModId);
                _showPaths = config.Define(
                    "show_paths", false, "界面",
                    () => "显示文件路径（排查用）",
                    () => "在修复面板底部显示目标目录、备份目录和最近一次备份位置。");
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[WaterTowerFixHub] 配置注册失败：" + ex);
            }
            Debug.Log("[WaterTowerFixHub] Init v1.0.0");
        }

        public static void Enable()
        {
            try
            {
                _harmony = new Harmony(HarmonyId);
                _harmony.PatchAll(Assembly.GetExecutingAssembly());
                Debug.Log("[WaterTowerFixHub] Harmony patch installed");
            }
            catch (Exception ex)
            {
                Debug.LogError("[WaterTowerFixHub] 启用失败：" + ex);
            }
        }

        public static void Disable()
        {
            try
            {
                if (_window != null && _window.IsAlive)
                    _window.Close();
                _window = null;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[WaterTowerFixHub] 关闭窗口失败：" + ex.Message);
            }
            try
            {
                if (_harmony != null)
                {
                    _harmony.UnpatchAll(HarmonyId);
                    _harmony = null;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[WaterTowerFixHub] 卸载 Harmony 失败：" + ex.Message);
            }
        }

        public static CustomUIWindow Open(LoadedMod mod)
        {
            CustomUIManager manager = CustomUIManager.Instance;
            if (manager == null)
            {
                Debug.LogError("[WaterTowerFixHub] 场景中没有 CustomUIManager，无法打开修复面板");
                return null;
            }

            bool meta = StoreUIManager.Instance != null;
            string layerId = meta ? "meta" : "menu";
            CustomUIBuilder b = manager.CreateWindow("fixhub:panel", Title, layerId, manager.optionUIPrefab)
                .SetCloseOnEscape(!meta);
            b.SetSize(760f, 620f);
            b.Center();

            b.BeginScrollFlexible();
            b.AddHeader("修复状态", "fixhub_header");
            b.AddLabel("选择要修复的 mod。安装只会写入 Mods 下的本地覆盖副本，不会改动工坊原件、存档或配置。", "fixhub_intro");
            b.AddSpace(6f);

            foreach (TargetDef def in TargetDefs)
            {
                string key = def.Key;
                b.BeginRow(4f, TextAnchor.MiddleLeft);
                b.AddLabel(def.DisplayName, "fixhub_name_" + key);
                b.AddFlexibleSpace();
                b.AddLabel("检测中…", "fixhub_status_" + key);
                b.End();

                b.AddButton("安装修复版", () => OnInstall(def), "fixhub_install_" + key);
                b.Last.SetFixedWidth(280f);
                b.AddLabel("", "fixhub_hint_" + key);
                b.AddSpace(10f);
            }

            b.AddSeparator(null, 4);
            b.AddButton("刷新状态", OnRefresh, "fixhub_refresh");
            b.Last.SetFixedWidth(200f);
            b.AddSpace(4f);
            b.AddToggle("显示文件路径与备份位置（排查用）", _showPaths != null && _showPaths.Value, OnShowPathsChanged, "fixhub_show_paths");
            b.AddLabel("", "fixhub_details");
            b.AddSpace(6f);
            b.End();

            b.AddSeparator(null, 2);
            b.AddLabel("", "fixhub_notice");
            b.AddWarning("安装完成后请退出并重新启动游戏，然后在「模组管理」里信任并启用对应的本地副本。若状态显示“本次未启用”，请先处理信任/启用。", "fixhub_warning");

            _window = b.Show();
            if (_window != null)
            {
                _window.Center();
                Refresh();
                UpdateDetails();
                SetNotice("", Neutral);
            }
            Debug.Log("[WaterTowerFixHub] 修复面板已打开");
            return _window;
        }

        private static void OnInstall(TargetDef def)
        {
            string message;
            Color color;
            try
            {
                InstallResult result = Install(def);
                message = result.Message;
                color = result.Ok ? Good : Warn;
                Debug.Log("[WaterTowerFixHub] " + (result.Ok ? "安装成功: " : "未安装: ") + def.Id + " - " + message);
            }
            catch (Exception ex)
            {
                message = "安装失败：" + ex.Message + "。若目标文件正被游戏占用，请完全退出游戏后重试。";
                color = Bad;
                Debug.LogError("[WaterTowerFixHub] 安装失败 " + def.Id + ": " + ex);
            }
            Refresh();
            UpdateDetails();
            SetNotice(message, color);
        }

        private static void OnRefresh()
        {
            Refresh();
            UpdateDetails();
            SetNotice("状态已刷新。", Neutral);
        }

        private static void OnShowPathsChanged(bool value)
        {
            if (_showPaths != null)
                _showPaths.Set(value);
            UpdateDetails();
        }

        private static void SetNotice(string text, Color color)
        {
            if (_window == null || !_window.IsAlive)
                return;
            CustomUIElement notice = _window.Get("fixhub_notice");
            if (notice != null)
                notice.SetText(text ?? "").SetTextColor(color);
        }

        private static void Refresh()
        {
            if (_window == null || !_window.IsAlive)
                return;
            foreach (TargetDef def in TargetDefs)
            {
                TargetStatus st = Evaluate(def);
                CustomUIElement status = _window.Get("fixhub_status_" + def.Key);
                if (status != null)
                    status.SetText(st.Label).SetTextColor(st.Color);
                CustomUIElement hint = _window.Get("fixhub_hint_" + def.Key);
                if (hint != null)
                    hint.SetText(st.Hint);
                CustomUIElement button = _window.Get("fixhub_install_" + def.Key);
                if (button != null)
                    button.SetText(st.ActionLabel).SetInteractable(st.CanInstall);
            }
        }

        private static void UpdateDetails()
        {
            if (_window == null || !_window.IsAlive)
                return;
            CustomUIElement details = _window.Get("fixhub_details");
            if (details == null)
                return;
            bool show = _showPaths != null && _showPaths.Value;
            details.SetVisible(show);
            if (!show)
                return;
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("目标目录（本地覆盖）：");
            foreach (TargetDef def in TargetDefs)
                sb.AppendLine("  " + TargetDir(def));
            sb.AppendLine("备份目录：" + BackupRoot());
            if (!string.IsNullOrEmpty(_lastBackup))
                sb.AppendLine("最近一次备份：" + _lastBackup);
            details.SetText(sb.ToString().TrimEnd());
        }

        private static TargetStatus Evaluate(TargetDef def)
        {
            TargetStatus st = new TargetStatus();
            try
            {
                string dir = TargetDir(def);
                st.Dir = dir;
                LoadedMod local = FindLocal(def.Id);

                if (local != null && !SamePath(local.FolderPath, dir))
                {
                    bool active = local.IsEnabled;
                    st.Label = active ? "已生效 · 其他本地副本" : "已安装 · 其他本地副本";
                    st.Hint = "当前加载的本地副本位于：" + local.FolderPath + "。无需重复安装。";
                    st.ActionLabel = "已安装";
                    st.CanInstall = false;
                    st.Color = active ? Good : Warn;
                    return st;
                }

                if (!IODirectory.Exists(dir))
                {
                    st.Label = "未安装";
                    st.Hint = "点击按钮安装内置修复版；安装后重启游戏，在模组管理中信任/启用。";
                    st.ActionLabel = "安装修复版";
                    st.Color = Warn;
                    return st;
                }

                string dllPath = IOPath.Combine(dir, def.DllName);
                if (!IOFile.Exists(dllPath))
                {
                    st.Label = "安装不完整（缺少 DLL）";
                    st.Hint = "点击按钮补全安装。";
                    st.ActionLabel = "补全安装";
                    st.Color = Warn;
                    return st;
                }

                byte[] expectedDll = LoadPayload(def, def.Resources[0]);
                if (!BytesEqual(IOFile.ReadAllBytes(dllPath), expectedDll))
                {
                    st.Label = "检测到其他版本";
                    st.Hint = "点击按钮备份并覆盖为内置修复版。";
                    st.ActionLabel = "覆盖为修复版";
                    st.Color = Warn;
                    return st;
                }

                foreach (ResourceSpec res in def.Resources)
                {
                    string path = IOPath.Combine(dir, res.RelativePath.Replace('/', IOPath.DirectorySeparatorChar));
                    if (!IOFile.Exists(path) || !BytesEqual(IOFile.ReadAllBytes(path), LoadPayload(def, res)))
                    {
                        st.Label = "安装不完整";
                        st.Hint = "点击按钮补全安装。";
                        st.ActionLabel = "补全安装";
                        st.Color = Warn;
                        return st;
                    }
                }

                if (local != null && !local.IsEnabled)
                {
                    st.Label = "已安装 · 本次未启用";
                    st.Hint = "请在「模组管理」里信任并启用它，然后重启游戏。";
                    st.ActionLabel = "已安装";
                    st.CanInstall = false;
                    st.Color = Warn;
                    return st;
                }

                if (local != null && local.IsEnabled)
                {
                    st.Label = "已生效 · 本次已加载";
                    st.Hint = "修复版已在本局游戏中运行。";
                    st.ActionLabel = "已生效";
                    st.CanInstall = false;
                    st.Color = Good;
                    return st;
                }

                st.Label = "已安装 · 重启后生效";
                st.Hint = "请退出并重新启动游戏，然后在「模组管理」里信任/启用它。";
                st.ActionLabel = "已安装";
                st.CanInstall = false;
                st.Color = Warn;
                return st;
            }
            catch (Exception ex)
            {
                st.Label = "检测失败";
                st.Hint = ex.Message;
                st.ActionLabel = "重试安装";
                st.Color = Bad;
                Debug.LogWarning("[WaterTowerFixHub] 检测 " + def.Id + " 失败：" + ex);
                return st;
            }
        }

        private static InstallResult Install(TargetDef def)
        {
            string dir = TargetDir(def);
            ValidatePayload(def);
            LoadedMod local = FindLocal(def.Id);
            if (local != null && SamePath(local.FolderPath, dir) && local.IsEnabled)
                return new InstallResult(false, "目标正在本次游戏中运行。请先完全退出游戏，再启动游戏打开面板安装或修复。");

            _lastBackup = "";
            bool backedUp = false;
            if (IODirectory.Exists(dir))
            {
                _lastBackup = BackupExisting(def, dir);
                backedUp = true;
            }

            foreach (ResourceSpec res in def.Resources)
            {
                string dest = IOPath.Combine(dir, res.RelativePath.Replace('/', IOPath.DirectorySeparatorChar));
                string parent = IOPath.GetDirectoryName(dest);
                if (!string.IsNullOrEmpty(parent))
                    IODirectory.CreateDirectory(parent);
                IOFile.WriteAllBytes(dest, LoadPayload(def, res));
            }

            string message = "安装成功。请退出并重启游戏，然后在「模组管理」里信任/启用「" + def.DisplayName + "」的本地副本。";
            if (backedUp)
                message += " 原副本已备份。";
            return new InstallResult(true, message);
        }

        private static string BackupExisting(TargetDef def, string dir)
        {
            string root = BackupRoot();
            IODirectory.CreateDirectory(root);
            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            string path = IOPath.Combine(root, def.Key + "-local-" + stamp);
            int suffix = 2;
            while (IODirectory.Exists(path))
            {
                path = IOPath.Combine(root, def.Key + "-local-" + stamp + "-" + suffix);
                suffix++;
            }
            CopyDirectory(dir, path);
            return path;
        }

        private static void CopyDirectory(string source, string dest)
        {
            IODirectory.CreateDirectory(dest);
            foreach (string file in IODirectory.GetFiles(source))
                IOFile.Copy(file, IOPath.Combine(dest, IOPath.GetFileName(file)), true);
            foreach (string sub in IODirectory.GetDirectories(source))
                CopyDirectory(sub, IOPath.Combine(dest, IOPath.GetFileName(sub)));
        }

        private static string BackupRoot()
        {
            return IOPath.Combine(Application.persistentDataPath, "WaterTowerFixHub", "backups");
        }

        private static string TargetDir(TargetDef def)
        {
            return IOPath.GetFullPath(IOPath.Combine(ModLoader.ModsPath, def.FolderName));
        }

        private static LoadedMod FindLocal(string modId)
        {
            LoadedMod first = null;
            List<LoadedMod> mods = ModLoader.Mods;
            foreach (LoadedMod mod in mods)
            {
                if (mod == null || mod.Manifest == null || mod.Manifest.ID != modId || mod.Source != ModSource.Local)
                    continue;
                if (first == null)
                    first = mod;
                if (mod.IsEnabled)
                    return mod;
            }
            return first;
        }

        private static bool SamePath(string a, string b)
        {
            string na = NormalizeDir(a);
            string nb = NormalizeDir(b);
            return string.Equals(na, nb, StringComparison.OrdinalIgnoreCase);
        }

        private static string NormalizeDir(string path)
        {
            if (string.IsNullOrEmpty(path))
                return "";
            try
            {
                return IOPath.GetFullPath(path).TrimEnd(IOPath.DirectorySeparatorChar, IOPath.AltDirectorySeparatorChar);
            }
            catch
            {
                return path.TrimEnd('\\', '/');
            }
        }

        private static string PayloadRoot()
        {
            string assemblyDir = IOPath.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
            return IOPath.Combine(assemblyDir, "payload");
        }

        private static string PayloadPath(TargetDef def, ResourceSpec res)
        {
            return IOPath.Combine(PayloadRoot(), def.PayloadFolder, res.RelativePath.Replace('/', IOPath.DirectorySeparatorChar));
        }

        private static byte[] LoadPayload(TargetDef def, ResourceSpec res)
        {
            string path = PayloadPath(def, res);
            if (!IOFile.Exists(path))
                throw new InvalidOperationException("缺少修复载荷文件：" + path + "。请确认 mod 文件夹完整解压，payload 目录与 DLL 在同一层。");
            return IOFile.ReadAllBytes(path);
        }

        private static void ValidatePayload(TargetDef def)
        {
            foreach (ResourceSpec res in def.Resources)
                LoadPayload(def, res);
        }

        private static bool BytesEqual(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length)
                return false;
            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] != b[i])
                    return false;
            }
            return true;
        }
    }
}
