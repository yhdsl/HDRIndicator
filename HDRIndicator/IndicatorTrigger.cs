namespace HDRIndicator
{
    public struct IndicatorTrigger
    {
        public IndicatorKey Key;
        public bool NewState;
        public string DisplayText;

    }

    public enum IndicatorKey
    {
        None,
        Hdr
    }
}
