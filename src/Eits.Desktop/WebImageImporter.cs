using System.Buffers.Binary;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Eits.Core;

namespace Eits.Desktop;

internal static class WebImageImporter
{
    const int MaxFileBytes=1024*1024;

    public static WebImage FromFile(string file)
    {
        using var input=File.OpenRead(file);
        if(input.Length<=0||input.Length>MaxFileBytes)
            throw new InvalidDataException("Choose a PNG file no larger than 1 MiB.");
        var bytes=new byte[(int)input.Length];
        input.ReadExactly(bytes);
        if(input.ReadByte()!=-1)throw new InvalidDataException("The PNG changed during import.");
        return FromPng(bytes);
    }

    internal static WebImage FromPng(byte[] bytes)
    {
        ReadOnlySpan<byte> data=bytes;
        if(data.Length<33||data.Length>MaxFileBytes||
            !data[..8].SequenceEqual(new byte[]{137,80,78,71,13,10,26,10})||
            BinaryPrimitives.ReadUInt32BigEndian(data[8..])!=13||!data.Slice(12,4).SequenceEqual("IHDR"u8))
            throw new InvalidDataException("Choose a valid PNG file no larger than 1 MiB.");
        uint width=BinaryPrimitives.ReadUInt32BigEndian(data[16..]),height=BinaryPrimitives.ReadUInt32BigEndian(data[20..]);
        if(width is <1 or >WebImage.MaxDimension||height is <1 or >WebImage.MaxDimension)
            throw new InvalidDataException("The image must be no larger than 512 × 512 pixels.");

        // Strip ancillary metadata before decoding. Preserve only the optional PNG transparency chunk.
        // Lab saves contain normalized raw BGRA, so opening a lab never invokes the PNG decoder.
        using var clean=new MemoryStream(data.Length);
        clean.Write(data[..33]);
        bool hasData=false,ended=false;
        int index=33;
        while(index<=data.Length-12)
        {
            uint size=BinaryPrimitives.ReadUInt32BigEndian(data[index..]);
            if(size>data.Length-index-12)throw new InvalidDataException("The PNG contains a truncated chunk.");
            var kind=data.Slice(index+4,4);
            var chunk=data.Slice(index,(int)size+12);
            index+=chunk.Length;
            if(kind.SequenceEqual("IEND"u8))
            {
                if(size!=0||index!=data.Length)throw new InvalidDataException("The PNG has an invalid end marker.");
                clean.Write(chunk);ended=true;break;
            }
            else if(kind.SequenceEqual("IDAT"u8)){clean.Write(chunk);hasData=true;}
            else if(kind.SequenceEqual("PLTE"u8)||kind.SequenceEqual("tRNS"u8))clean.Write(chunk);
            else if((kind[0]&32)==0)throw new InvalidDataException("The PNG uses an unsupported critical chunk.");
        }
        if(!hasData||!ended)throw new InvalidDataException("The PNG is missing image data or an end marker.");
        clean.Position=0;
        try
        {
            var decoder=new PngBitmapDecoder(clean,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
            if(decoder.Frames.Count!=1)throw new InvalidDataException("Choose a single-frame PNG image.");
            var frame=decoder.Frames[0];
            if(frame.PixelWidth!=width||frame.PixelHeight!=height)
                throw new InvalidDataException("The PNG dimensions do not match its header.");
            BitmapSource pixels=new FormatConvertedBitmap(frame,PixelFormats.Bgra32,null,0);
            int stride=(int)width*4;
            var bgra=new byte[stride*(int)height];
            pixels.CopyPixels(bgra,stride,0);
            return new((int)width,(int)height,bgra);
        }
        catch(Exception ex) when(ex is ArgumentException or NotSupportedException or InvalidOperationException or FormatException or COMException)
        {
            throw new InvalidDataException("Windows could not decode this PNG image.",ex);
        }
    }

    public static BitmapSource ForDisplay(WebImage image)
    {
        if(!image.Valid())throw new InvalidDataException("The served image was invalid.");
        var source=BitmapSource.Create(image.Width,image.Height,96,96,PixelFormats.Bgra32,null,image.Bgra,image.Width*4);
        source.Freeze();
        return source;
    }
}
