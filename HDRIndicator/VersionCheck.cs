using System;
using System.Diagnostics;
using System.Net;
using System.Reflection;
using System.Windows.Forms;

namespace HDRIndicator
{
    /// <summary>
    /// This class checks if a new version is available.
    /// </summary>
    public static class VersionCheck
    {
        private static string version;

        public static string UserAgent =>
            "Mozilla/4.0 (compatible; MSIE 7.0; " + Environment.OSVersion.ToString() + "; " + (Environment.Is64BitOperatingSystem? "Win64; x64" : "Win32; x86") + ") Trident 7.0 (KHTML, like Gecko) HDRIndicator/" + version;

        static VersionCheck()
        {
            Assembly assembly = Assembly.GetExecutingAssembly();
            FileVersionInfo fvi = FileVersionInfo.GetVersionInfo(assembly.Location);
            version = fvi.FileVersion;
        }

        public static async void IsLatestVersion(Action<string> callback, bool isManualCheck)
        {
            using (var client = new WebClient())
            {
                client.Headers.Add(HttpRequestHeader.UserAgent, UserAgent);
                ServicePointManager.Expect100Continue = true;
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
                try
                {
                    var data = await client.DownloadStringTaskAsync(URLs.VersionCheck);
                    callback?.Invoke(data);
                }
                catch (Exception e)
                {
                    if (isManualCheck)
                        MessageBox.Show("An error occured while searching for updates:\r\n" + e.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);

                    callback?.Invoke(null);
                }
            }
        }
    }

    internal sealed class VersionManifest
    {
        public string version { get; set; }
    }
}
