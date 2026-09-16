using System;

namespace HDRIndicator
{
    public class Versions
    {
        public static bool IsWindows11 => Environment.OSVersion.Version.Major >= 10 && Environment.OSVersion.Version.Build >= 22000;
    }
}
