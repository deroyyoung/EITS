namespace Eits.Core;

/// <summary>Packed 32-bit BGRA pixels; saved labs contain no executable image format or file path.</summary>
public sealed record WebImage(int Width,int Height,byte[] Bgra)
{
    public const int MaxDimension=512;
    public const int MaxLabBytes=2*1024*1024;

    public bool Valid()=>Width is >=1 and <=MaxDimension && Height is >=1 and <=MaxDimension &&
        Bgra is not null && Bgra.Length==Width*Height*4;
}
