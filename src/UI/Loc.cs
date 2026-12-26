// Chronicon 工具箱 —— 界面双语辅助（中文 / English）
using System;

namespace ChroniconToolbox.UI
{
    internal static class Loc
    {
        public static bool English;

        public static void SetEnglish(bool en)
        {
            English = en;
        }

        public static string T(string zh, string en)
        {
            return English ? en : zh;
        }
    }
}
