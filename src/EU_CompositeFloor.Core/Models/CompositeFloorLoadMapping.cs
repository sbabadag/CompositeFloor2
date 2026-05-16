namespace EU_CompositeFloor.Core.Models
{
    /// <summary>
    /// Maps a composite-floor load nature (dead, live, …) to an RSA load case name.
    /// </summary>
    public sealed class CompositeFloorLoadMapping
    {
        public string Name { get; set; }
        public string Nature { get; set; }
        public string RsaLoadCase { get; set; }
    }
}
