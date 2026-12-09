using System;
using UnityEngine;

namespace IsometricPrototype.Login
{
    public enum LoginDisplayMode
    {
        BorderlessFullscreen = 0,
        ExclusiveFullscreen = 1,
        Windowed = 2
    }

    public readonly struct LoginResolutionOption
    {
        public int Width { get; }
        public int Height { get; }
        public string Label { get; }

        public LoginResolutionOption(int width, int height, string label)
        {
            Width = width;
            Height = height;
            Label = label;
        }
    }

    [Serializable]
    public struct LoginSettingsData : IEquatable<LoginSettingsData>
    {
        public int MasterVolume;
        public int BgmVolume;
        public int SfxVolume;
        public LoginDisplayMode DisplayMode;
        public int ResolutionIndex;
        public string LastSectorId;

        public bool HasSavedProgress => !string.IsNullOrWhiteSpace(LastSectorId);

        public static LoginSettingsData CreateDefaults()
        {
            return new LoginSettingsData
            {
                MasterVolume = 80,
                BgmVolume = 65,
                SfxVolume = 85,
                DisplayMode = LoginDisplayMode.BorderlessFullscreen,
                ResolutionIndex = 1, // 1600×900
                LastSectorId = string.Empty
            };
        }

        public LoginSettingsData Sanitized()
        {
            LoginSettingsData copy = this;
            copy.MasterVolume = Mathf.Clamp(copy.MasterVolume, 0, 100);
            copy.BgmVolume = Mathf.Clamp(copy.BgmVolume, 0, 100);
            copy.SfxVolume = Mathf.Clamp(copy.SfxVolume, 0, 100);
            if (!Enum.IsDefined(typeof(LoginDisplayMode), copy.DisplayMode))
                copy.DisplayMode = LoginDisplayMode.BorderlessFullscreen;
            copy.ResolutionIndex = Mathf.Clamp(copy.ResolutionIndex, 0, LoginSettingsStore.ResolutionOptions.Length - 1);
            copy.LastSectorId = copy.LastSectorId ?? string.Empty;
            return copy;
        }

        public bool Equals(LoginSettingsData other)
        {
            return MasterVolume == other.MasterVolume
                && BgmVolume == other.BgmVolume
                && SfxVolume == other.SfxVolume
                && DisplayMode == other.DisplayMode
                && ResolutionIndex == other.ResolutionIndex
                && string.Equals(LastSectorId ?? string.Empty, other.LastSectorId ?? string.Empty, StringComparison.Ordinal);
        }

        public override bool Equals(object obj) => obj is LoginSettingsData other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = MasterVolume;
                hash = (hash * 397) ^ BgmVolume;
                hash = (hash * 397) ^ SfxVolume;
                hash = (hash * 397) ^ (int)DisplayMode;
                hash = (hash * 397) ^ ResolutionIndex;
                hash = (hash * 397) ^ (LastSectorId != null ? LastSectorId.GetHashCode() : 0);
                return hash;
            }
        }
    }

    /// <summary>
    /// 系统设置与终端进度 PlayerPrefs 持久化存储，提供实时音频与显示模式应用。
    /// </summary>
    public static class LoginSettingsStore
    {
        public const string DefaultKeyPrefix = "AccessMaze.Login.";

        private const string MasterSuffix = "MasterVolume";
        private const string BgmSuffix = "BgmVolume";
        private const string SfxSuffix = "SfxVolume";
        private const string DisplayModeSuffix = "DisplayMode";
        private const string ResolutionIndexSuffix = "ResolutionIndex";
        private const string LastSectorSuffix = "LastSectorId";

        public static readonly LoginResolutionOption[] ResolutionOptions =
        {
            new LoginResolutionOption(1920, 1080, "1920×1080"),
            new LoginResolutionOption(1600, 900, "1600×900"),
            new LoginResolutionOption(1280, 720, "1280×720")
        };

        public static readonly string[] DisplayModeLabels =
        {
            "无边框全屏",
            "独占全屏",
            "窗口模式"
        };

        public static event Action<LoginSettingsData> SettingsChanged;

        public static LoginSettingsData Load(string keyPrefix = DefaultKeyPrefix)
        {
            string prefix = NormalizePrefix(keyPrefix);
            LoginSettingsData defaults = LoginSettingsData.CreateDefaults();
            var data = new LoginSettingsData
            {
                MasterVolume = PlayerPrefs.GetInt(prefix + MasterSuffix, defaults.MasterVolume),
                BgmVolume = PlayerPrefs.GetInt(prefix + BgmSuffix, defaults.BgmVolume),
                SfxVolume = PlayerPrefs.GetInt(prefix + SfxSuffix, defaults.SfxVolume),
                DisplayMode = (LoginDisplayMode)PlayerPrefs.GetInt(prefix + DisplayModeSuffix, (int)defaults.DisplayMode),
                ResolutionIndex = PlayerPrefs.GetInt(prefix + ResolutionIndexSuffix, defaults.ResolutionIndex),
                LastSectorId = PlayerPrefs.GetString(prefix + LastSectorSuffix, defaults.LastSectorId)
            };
            return data.Sanitized();
        }

        public static LoginSettingsData Save(LoginSettingsData data, string keyPrefix = DefaultKeyPrefix)
        {
            string prefix = NormalizePrefix(keyPrefix);
            LoginSettingsData clean = data.Sanitized();
            PlayerPrefs.SetInt(prefix + MasterSuffix, clean.MasterVolume);
            PlayerPrefs.SetInt(prefix + BgmSuffix, clean.BgmVolume);
            PlayerPrefs.SetInt(prefix + SfxSuffix, clean.SfxVolume);
            PlayerPrefs.SetInt(prefix + DisplayModeSuffix, (int)clean.DisplayMode);
            PlayerPrefs.SetInt(prefix + ResolutionIndexSuffix, clean.ResolutionIndex);
            PlayerPrefs.SetString(prefix + LastSectorSuffix, clean.LastSectorId);
            PlayerPrefs.Save();
            return clean;
        }

        public static LoginSettingsData ResetToDefaults(string keyPrefix = DefaultKeyPrefix, bool preserveProgress = true)
        {
            string previousSector = preserveProgress ? Load(keyPrefix).LastSectorId : string.Empty;
            LoginSettingsData defaults = LoginSettingsData.CreateDefaults();
            defaults.LastSectorId = previousSector;
            return Save(defaults, keyPrefix);
        }

        public static void DeleteKeys(string keyPrefix)
        {
            string prefix = NormalizePrefix(keyPrefix);
            PlayerPrefs.DeleteKey(prefix + MasterSuffix);
            PlayerPrefs.DeleteKey(prefix + BgmSuffix);
            PlayerPrefs.DeleteKey(prefix + SfxSuffix);
            PlayerPrefs.DeleteKey(prefix + DisplayModeSuffix);
            PlayerPrefs.DeleteKey(prefix + ResolutionIndexSuffix);
            PlayerPrefs.DeleteKey(prefix + LastSectorSuffix);
            PlayerPrefs.Save();
        }

        public static void SaveLastSector(string sectorId, string keyPrefix = DefaultKeyPrefix)
        {
            string prefix = NormalizePrefix(keyPrefix);
            PlayerPrefs.SetString(prefix + LastSectorSuffix, sectorId ?? string.Empty);
            PlayerPrefs.Save();
        }

        public static void ApplyAudio(LoginSettingsData data)
        {
            LoginSettingsData clean = data.Sanitized();
            AudioListener.volume = clean.MasterVolume / 100f;
            SettingsChanged?.Invoke(clean);
        }

        public static void ApplyDisplay(LoginSettingsData data)
        {
            LoginSettingsData clean = data.Sanitized();
            LoginResolutionOption res = ResolutionOptions[clean.ResolutionIndex];
            FullScreenMode mode = ToFullScreenMode(clean.DisplayMode);
            Screen.SetResolution(res.Width, res.Height, mode);
            SettingsChanged?.Invoke(clean);
        }

        public static void ApplyAll(LoginSettingsData data)
        {
            LoginSettingsData clean = data.Sanitized();
            AudioListener.volume = clean.MasterVolume / 100f;
            LoginResolutionOption res = ResolutionOptions[clean.ResolutionIndex];
            Screen.SetResolution(res.Width, res.Height, ToFullScreenMode(clean.DisplayMode));
            SettingsChanged?.Invoke(clean);
        }

        public static FullScreenMode ToFullScreenMode(LoginDisplayMode mode)
        {
            switch (mode)
            {
                case LoginDisplayMode.ExclusiveFullscreen:
                    return FullScreenMode.ExclusiveFullScreen;
                case LoginDisplayMode.Windowed:
                    return FullScreenMode.Windowed;
                default:
                    return FullScreenMode.FullScreenWindow;
            }
        }

        public static float GetEffectiveSfxVolume(LoginSettingsData data)
        {
            LoginSettingsData clean = data.Sanitized();
            return (clean.MasterVolume / 100f) * (clean.SfxVolume / 100f);
        }

        private static string NormalizePrefix(string keyPrefix)
        {
            return string.IsNullOrEmpty(keyPrefix) ? DefaultKeyPrefix : keyPrefix;
        }
    }
}
