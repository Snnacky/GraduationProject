using System;

namespace IsometricPrototype.Login
{
    public enum LoginScreenStage
    {
        LockoutSplash = 0,
        Handshake = 1,
        TerminalHub = 2,
        EnteringFacility = 3
    }

    public enum LoginWorkspacePanel
    {
        None = 0,
        SectorSelect = 1,
        OpsBriefing = 2,
        SystemSettings = 3,
        ExitConfirm = 4
    }

    public enum LoginRuleSeverity
    {
        Normal = 0,
        Warning = 1,
        Alert = 2
    }

    public sealed class LoginSectorInfo
    {
        public string Id { get; }
        public string Name { get; }
        public string Mechanics { get; }
        public string Description { get; }
        public bool IsPlayable { get; }
        public string BadgeText { get; }
        public string TargetSceneName { get; }

        public LoginSectorInfo(
            string id,
            string name,
            string mechanics,
            string description,
            bool isPlayable,
            string badgeText,
            string targetSceneName)
        {
            Id = id;
            Name = name;
            Mechanics = mechanics;
            Description = description;
            IsPlayable = isPlayable;
            BadgeText = badgeText;
            TargetSceneName = targetSceneName;
        }
    }

    public readonly struct LoginControlBinding
    {
        public string ActionLabel { get; }
        public string KeyCap { get; }

        public LoginControlBinding(string actionLabel, string keyCap)
        {
            ActionLabel = actionLabel;
            KeyCap = keyCap;
        }
    }

    public readonly struct LoginCoreRule
    {
        public string Title { get; }
        public string Summary { get; }
        public LoginRuleSeverity Severity { get; }

        public LoginCoreRule(string title, string summary, LoginRuleSeverity severity)
        {
            Title = title;
            Summary = summary;
            Severity = severity;
        }
    }

    /// <summary>
    /// 《权限迷城》登录终端静态区域、键位与核心规则元数据。
    /// 严格对应《权限迷城_游戏策划案_V1.0》六大关卡规划与确认后的 V2 设计方案。
    /// </summary>
    public static class LoginSectorCatalog
    {
        public const string DemoSceneName = "Isometric25DPrototype";
        public const string DefaultPlayableSectorId = "SEC-03";

        public static readonly LoginSectorInfo[] Sectors =
        {
            new LoginSectorInfo(
                "SEC-01",
                "借来的钥匙",
                "接入 · 授权 · 撤销",
                "单令牌基础教学关：接入维护终端，授权门禁 D1 读取记录并观察安全关门返还规则。",
                false,
                "待开放",
                string.Empty),
            new LoginSectorInfo(
                "SEC-02",
                "盲区之间",
                "摄像头 · 单令牌调度",
                "利用墙体凹室盲区，在暂停摄像头与开启门禁之间周转唯一授权令牌。",
                false,
                "待开放",
                string.Empty),
            new LoginSectorInfo(
                "SEC-03",
                "隔离作业",
                "中继 · 警报传播 · 只读设备",
                "2.5D 核心演示关：通过门禁后切断中继 J1 隔离只读摄像头 C1，阻断中央警报上传并完成读取。",
                true,
                "可接入 DEMO",
                DemoSceneName),
            new LoginSectorInfo(
                "SEC-04",
                "协同维护",
                "维修机器人 · 双令牌协作",
                "双令牌协作关：命令维修机器人持续为终端供电，同时暂停监控摄像头完成上传。",
                false,
                "待开放",
                string.Empty),
            new LoginSectorInfo(
                "SEC-05",
                "声东击西",
                "安保机器人 · 声音诱导",
                "双路线潜行关：借助检修噪声引开巡逻安保机器人，选择门禁或监控走廊突入。",
                false,
                "待开放",
                string.Empty),
            new LoginSectorInfo(
                "SEC-06",
                "最终审计",
                "全规则组合考验",
                "三区连续审计：串联隔离断网、机器人供电、声东击西与撤离门禁，恢复设施权限。",
                false,
                "待开放",
                string.Empty)
        };

        public static readonly LoginControlBinding[] ControlBindings =
        {
            new LoginControlBinding("2.5D 等距八方向移动", "WASD / 方向键"),
            new LoginControlBinding("潜行移动（降低脚步声）", "按住 Shift"),
            new LoginControlBinding("接入终端 / 切换中继", "E"),
            new LoginControlBinding("战术网络暂停视图", "Tab"),
            new LoginControlBinding("选择设备 / 取消选择", "鼠标左 / 右键"),
            new LoginControlBinding("暂停菜单 / 收起面板", "Esc")
        };

        public static readonly LoginCoreRule[] CoreRules =
        {
            new LoginCoreRule(
                "并发授权令牌（上限 2 枚）",
                "每台受控设备占用1枚令牌；门禁撤销后需门口无人并安全关闭才返还令牌。",
                LoginRuleSeverity.Normal),
            new LoginCoreRule(
                "物理中继与断网权衡",
                "中继断开后，下游警报无法上传至控制器，但受控门禁也会同步失联并结束授权。",
                LoginRuleSeverity.Warning),
            new LoginCoreRule(
                "逐跳实时警报传播",
                "摄像头确认暴露后发出红色脉冲（0.75s/跳）；警报抵达控制器后断网无法撤销警戒。",
                LoginRuleSeverity.Alert)
        };

        public static int PlayableCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < Sectors.Length; i++)
                {
                    if (Sectors[i].IsPlayable) count++;
                }
                return count;
            }
        }

        public static LoginSectorInfo FindSector(string sectorId)
        {
            if (!string.IsNullOrEmpty(sectorId))
            {
                for (int i = 0; i < Sectors.Length; i++)
                {
                    if (string.Equals(Sectors[i].Id, sectorId, StringComparison.OrdinalIgnoreCase))
                        return Sectors[i];
                }
            }

            for (int i = 0; i < Sectors.Length; i++)
            {
                if (Sectors[i].IsPlayable) return Sectors[i];
            }

            return Sectors[0];
        }
    }
}
