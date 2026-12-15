namespace p5r.accessibility.Audio;

/// <summary>THE SOUNDS FILE'S KEY (<see cref="SoundPack"/>; tools\release\sound_pack.py reads it from here). Private: the public copy
/// (tools\release\github_export.py) writes a dummy here - its sounds file is not the release's, and the release's stays locked to it.
/// Haru, 2026-10-29: "I want to encrypt the sounds file that my friend uses".</summary>
// the public copy: the release's key is not part of it
internal static class SoundPackKey
{
    internal static readonly byte[] Bytes = Convert.FromHexString("0000000000000000000000000000000000000000000000000000000000000000");
}
