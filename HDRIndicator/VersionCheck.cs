using System;
using System.Net;
using System.Windows.Forms;

namespace HDRIndicator
{
    /// <summary>
    /// This class checks if a new version is available.
    /// </summary>
    public static class VersionCheck
    {
        public static async void IsLatestVersion(Action<string> callback, bool isManualCheck)
        {
            using (var client = new WebClient())
            {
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
