using UnityEngine;

namespace AccessMaze
{
    public static class ProjectTypography
    {
        public const string PrimaryFontResourcePath = "Fonts/AaYuanWeiTuSi";

        public static Font LoadPrimaryFont()
        {
            // Resources 返回共享字体资产，由引擎管理生命周期，使用方不得销毁。
            Font font = Resources.Load<Font>(PrimaryFontResourcePath);
            if (font == null)
                throw new MissingReferenceException("缺少项目字体：Resources/Fonts/AaYuanWeiTuSi.ttf。");
            return font;
        }
    }
}
