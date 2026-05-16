namespace EU_CompositeFloor.Core.Models
{
    /// <summary>
    /// Structural role used to decide whether composite floor design applies.
    /// </summary>
    public enum BarMemberRole
    {
        Unknown = 0,
        InnerSubBeam,
        FrameBeam,
        Column,
        Other
    }
}
