namespace CapsLockIndicatorV3
{
    static class URLs
    {
        public const string MainWebsite = GithubRepo;
        public const string GithubRepo = "https://github.com/yhdsl/HDRIndicator";

        public const string ServiceEndpointBase = "https://cli.jonaskohl.de/";

        public const string KBUpdateCheck = ServiceEndpointBase + "kb/?a=updatecheck";
        public const string ClientSupported = ServiceEndpointBase + "eolcheck";
        public const string VersionCheck = ServiceEndpointBase + "!/version?details&xml&newClient3=true";
    }
}
