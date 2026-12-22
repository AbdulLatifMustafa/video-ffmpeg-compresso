namespace FFmpegVideoCompressor.Models
{
    public sealed class ComboOption
    {
        public string Value { get; }
        public string Display { get; }

        public ComboOption(string value, string display)
        {
            Value = value;
            Display = display;
        }

        public override string ToString() => Display;
    }
}
