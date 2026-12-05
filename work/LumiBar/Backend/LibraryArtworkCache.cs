using System.Buffers.Binary;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;

namespace LumiBar;

internal sealed class LibraryArtworkCache
{
    internal const int MaxBytes=8*1024*1024;
    internal const int MaxEntries=300;
    internal const long MaxCacheBytes=32*1024*1024;
    private readonly string _directory;
    internal string DirectoryPath=>_directory;
    internal Action<string>? InspectTrace {get;set;}
    private readonly Func<LyricLibraryEntry,CancellationToken,Task<byte[]?>> _fetch;
    private readonly SemaphoreSlim _downloads=new(2),_writes=new(1);
    private readonly SemaphoreSlim[] _keys=Enumerable.Range(0,32).Select(_=>new SemaphoreSlim(1)).ToArray();
    private readonly Dictionary<string,DateTimeOffset> _misses=new(StringComparer.Ordinal);
    private readonly Dictionary<string,string> _remembered=new(StringComparer.Ordinal);
    private readonly object _state=new();

    internal LibraryArtworkCache(string? directory=null):this(directory,OnlineLyricCatalog.FindArtwork){}
    internal LibraryArtworkCache(string? directory,Func<LyricLibraryEntry,CancellationToken,Task<byte[]?>> fetch)
    {_directory=Path.GetFullPath(directory??Path.Combine(Preferences.DataPath,"lyric-artwork"));_fetch=fetch;}

    internal static string Key(LyricLibraryEntry entry)
    {
        static string Normalize(string value)=>string.Join(" ",value.Normalize(NormalizationForm.FormKC)
            .Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant();
        var identity=!string.IsNullOrWhiteSpace(entry.Artist)&&!string.IsNullOrWhiteSpace(entry.Album)
            ?System.Text.Json.JsonSerializer.Serialize(new[]{"album",Normalize(entry.Artist),Normalize(entry.Album)})
            :System.Text.Json.JsonSerializer.Serialize(new[]{"recording",entry.Key});
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(identity))).ToLowerInvariant();
    }

    internal async Task RememberAsync(LyricLibraryEntry entry,byte[] bytes,CancellationToken ct=default)
    {
        ct.ThrowIfCancellationRequested();
        if(!IsValidImage(bytes))return;
        var key=Key(entry);var hash=Convert.ToHexString(SHA256.HashData(bytes));
        lock(_state)if(_remembered.GetValueOrDefault(key)==hash)return;
        await _writes.WaitAsync(ct);
        try
        {
            lock(_state)if(_remembered.GetValueOrDefault(key)==hash)return;
            await Write(key,await Thumbnail(bytes,ct),ct);
            lock(_state)
            {
                if(_remembered.Count>=256)_remembered.Remove(_remembered.Keys.First());
                _remembered[key]=hash;_misses.Remove(key);
            }
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){}
        finally{_writes.Release();}
    }

    internal async Task<byte[]?> GetAsync(LyricLibraryEntry entry,bool allowOnline,CancellationToken ct=default)
    {
        var key=Key(entry);
        if(await Read(key,ct) is {} cached)return cached;
        if(!allowOnline||string.IsNullOrWhiteSpace(entry.Title)||string.IsNullOrWhiteSpace(entry.Artist))return null;
        var gate=_keys[Convert.ToInt32(key[..2],16)%_keys.Length];
        await gate.WaitAsync(ct);
        try
        {
            if(await Read(key,ct) is {} available)return available;
            lock(_state)if(_misses.TryGetValue(key,out var until)&&until>DateTimeOffset.UtcNow)return null;
            await _downloads.WaitAsync(ct);
            try
            {
                using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);
                timeout.CancelAfter(TimeSpan.FromSeconds(12));
                byte[]? bytes=null;
                try{bytes=await _fetch(entry,timeout.Token);}
                catch(Exception ex) when(!ct.IsCancellationRequested&&ex is
                    (HttpRequestException or IOException or InvalidDataException or UnauthorizedAccessException or System.Text.Json.JsonException or OperationCanceledException)){}
                ct.ThrowIfCancellationRequested();
                await _writes.WaitAsync(ct);
                try
                {
                    // A native player cover arriving during a catalog lookup wins.
                    if(await Read(key,ct,true) is {} native)return native;
                    if(bytes!=null&&IsValidImage(bytes))
                    {
                        bytes=await Thumbnail(bytes,ct);
                        try{await Write(key,bytes,ct);}catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){}
                        return bytes;
                    }
                    lock(_state)
                    {
                        if(_misses.Count>=256)_misses.Remove(_misses.Keys.First());
                        _misses[key]=DateTimeOffset.UtcNow.AddMinutes(3);
                    }
                    return null;
                }
                finally{_writes.Release();}
            }
            finally{_downloads.Release();}
        }
        finally{gate.Release();}
    }

    private async Task<byte[]?> Read(string key,CancellationToken ct,bool writesHeld=false)
    {
        ct.ThrowIfCancellationRequested();
        try
        {
            await using var stream=new FileStream(Path.Combine(_directory,key+".img"),FileMode.Open,FileAccess.Read,
                FileShare.ReadWrite|FileShare.Delete,8192,FileOptions.Asynchronous|FileOptions.SequentialScan);
            if(stream.Length is <=0 or >MaxBytes)return null;
            var bytes=await ReadBounded(stream,ct);
            await stream.DisposeAsync();
            InspectTrace?.Invoke($"read bytes={bytes.Length}; valid={IsValidImage(bytes)}");
            if(!IsValidImage(bytes))return null;
            var thumbnail=await Thumbnail(bytes,ct);
            InspectTrace?.Invoke($"thumbnail bytes={thumbnail.Length}; same={ReferenceEquals(thumbnail,bytes)}");
            if(!ReferenceEquals(thumbnail,bytes))
            {
                if(!writesHeld)await _writes.WaitAsync(ct);
                try
                {
                    // A late thumbnail migration must not replace a newer native cover.
                    var path=Path.Combine(_directory,key+".img");
                    await using var current=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete,8192,true);
                    var latest=await ReadBounded(current,ct);
                    await current.DisposeAsync();
                    if(latest.AsSpan().SequenceEqual(bytes))await Write(key,thumbnail,ct);
                    else return IsValidImage(latest)?await Thumbnail(latest,ct):null;
                }
                catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException){InspectTrace?.Invoke($"thumbnail write skipped {ex.GetType().Name} 0x{ex.HResult:x8}");}
                finally{if(!writesHeld)_writes.Release();}
            }
            try{File.SetLastWriteTimeUtc(Path.Combine(_directory,key+".img"),DateTime.UtcNow);}catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){}
            return thumbnail;
        }
        catch(Exception ex) when(ex is IOException or InvalidDataException or UnauthorizedAccessException){InspectTrace?.Invoke($"read failed {ex.GetType().Name} 0x{ex.HResult:x8}");return null;}
    }

    private async Task Write(string key,byte[] bytes,CancellationToken ct)
    {
        Directory.CreateDirectory(_directory);
        var destination=Path.Combine(_directory,key+".img");
        var temporary=Path.Combine(_directory,key+"."+Guid.NewGuid().ToString("N")+".tmp");
        try{await File.WriteAllBytesAsync(temporary,bytes,ct);ct.ThrowIfCancellationRequested();File.Move(temporary,destination,true);Prune();}
        finally{try{if(File.Exists(temporary))File.Delete(temporary);}catch(IOException){}catch(UnauthorizedAccessException){}}
    }

    // Disk and decoded-memory costs are bounded even when players provide full-size artwork.
    private static async Task<byte[]> Thumbnail(byte[] bytes,CancellationToken ct)
    {
#if WINDOWS
        try
        {
            using var input=new Windows.Storage.Streams.InMemoryRandomAccessStream();
            using(var writer=new Windows.Storage.Streams.DataWriter(input))
            {writer.WriteBytes(bytes);await writer.StoreAsync();writer.DetachStream();}
            input.Seek(0);
            var decoder=await Windows.Graphics.Imaging.BitmapDecoder.CreateAsync(input);
            if(Math.Max(decoder.PixelWidth,decoder.PixelHeight)<=256&&bytes.Length<=256*1024)return bytes;
            var scale=Math.Min(1,256d/Math.Max(decoder.PixelWidth,decoder.PixelHeight));
            using var output=new Windows.Storage.Streams.InMemoryRandomAccessStream();
            var encoder=await Windows.Graphics.Imaging.BitmapEncoder.CreateForTranscodingAsync(output,decoder);
            encoder.BitmapTransform.ScaledWidth=Math.Max(1,(uint)Math.Round(decoder.PixelWidth*scale));
            encoder.BitmapTransform.ScaledHeight=Math.Max(1,(uint)Math.Round(decoder.PixelHeight*scale));
            encoder.IsThumbnailGenerated=false;
            await encoder.FlushAsync();
            ct.ThrowIfCancellationRequested();
            output.Seek(0);
            using var reader=new Windows.Storage.Streams.DataReader(output);
            await reader.LoadAsync((uint)output.Size);
            var result=new byte[checked((int)output.Size)];reader.ReadBytes(result);
            return IsValidImage(result)?result:bytes;
        }
        catch(OperationCanceledException){throw;}
        catch(Exception){return bytes;}
#else
        await Task.CompletedTask;
        return bytes;
#endif
    }

    internal void Prune(IReadOnlySet<string>? referencedKeys=null)
    {
        try
        {
            var files=new DirectoryInfo(_directory).EnumerateFiles("*.img")
                .OrderByDescending(file=>file.LastWriteTimeUtc).ToArray();
            long keptBytes=0;var kept=0;
            foreach(var file in files)
            {
                // A grace period protects covers written before a new lyric entry reaches the UI snapshot.
                var orphan=referencedKeys!=null&&!referencedKeys.Contains(Path.GetFileNameWithoutExtension(file.Name))&&
                    file.LastWriteTimeUtc<DateTime.UtcNow.AddDays(-7);
                if(orphan||kept>=MaxEntries||keptBytes+file.Length>MaxCacheBytes)
                {try{file.Delete();}catch(IOException){}catch(UnauthorizedAccessException){}}
                else{kept++;keptBytes+=file.Length;}
            }
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){}
    }

    internal static async Task<byte[]> ReadBounded(Stream stream,CancellationToken ct)
    {
        using var output=new MemoryStream();var buffer=new byte[16384];int count;
        while((count=await stream.ReadAsync(buffer,ct))>0)
        {if(output.Length+count>MaxBytes)throw new InvalidDataException("封面文件超过 8 MB。");output.Write(buffer,0,count);}
        return output.ToArray();
    }

    internal static bool IsValidImage(ReadOnlySpan<byte> bytes)
    {
        if(bytes.Length is <20 or >MaxBytes)return false;
        static bool Size(long width,long height)=>width is >0 and <=8192&&height is >0 and <=8192&&width*height<=32_000_000;
        if(bytes.StartsWith(new byte[]{137,80,78,71,13,10,26,10}))
        {
            if(bytes.Length<45||BinaryPrimitives.ReadUInt32BigEndian(bytes[8..])!=13||!bytes.Slice(12,4).SequenceEqual("IHDR"u8)||
                !Size(BinaryPrimitives.ReadUInt32BigEndian(bytes[16..]),BinaryPrimitives.ReadUInt32BigEndian(bytes[20..])))return false;
            var data=false;var offset=8;
            while(offset+12<=bytes.Length)
            {
                var length=BinaryPrimitives.ReadUInt32BigEndian(bytes[offset..]);
                if(length>bytes.Length-offset-12)return false;
                var tag=bytes.Slice(offset+4,4);data|=tag.SequenceEqual("IDAT"u8)&&length>0;
                offset+=12+(int)length;
                if(tag.SequenceEqual("IEND"u8))return data&&length==0&&offset==bytes.Length;
            }
            return false;
        }
        if(bytes[0]==0xff&&bytes[1]==0xd8&&bytes.LastIndexOf(new byte[]{0xff,0xd9})>=2)
        {
            var offset=2;
            while(offset+4<=bytes.Length)
            {
                if(bytes[offset++]!=0xff)return false;
                while(offset<bytes.Length&&bytes[offset]==0xff)offset++;
                if(offset+3>bytes.Length)return false;
                var marker=bytes[offset++];
                if(marker is 0xd8 or 0xd9 or 0xda)return false;
                var length=BinaryPrimitives.ReadUInt16BigEndian(bytes[offset..]);
                if(length<2||offset+length>bytes.Length)return false;
                if(marker is 0xc0 or 0xc1 or 0xc2 or 0xc3 or 0xc5 or 0xc6 or 0xc7 or 0xc9 or 0xca or 0xcb or 0xcd or 0xce or 0xcf)
                    return length>=8&&Size(BinaryPrimitives.ReadUInt16BigEndian(bytes[(offset+5)..]),BinaryPrimitives.ReadUInt16BigEndian(bytes[(offset+3)..]));
                offset+=length;
            }
            return false;
        }
        if(bytes.StartsWith("GIF87a"u8)||bytes.StartsWith("GIF89a"u8))
            return bytes[^1]==0x3b&&Size(BinaryPrimitives.ReadUInt16LittleEndian(bytes[6..]),BinaryPrimitives.ReadUInt16LittleEndian(bytes[8..]));
        if(bytes.StartsWith("RIFF"u8)&&bytes.Slice(8,4).SequenceEqual("WEBP"u8)&&BinaryPrimitives.ReadUInt32LittleEndian(bytes[4..])==bytes.Length-8)
        {
            if(bytes.Length>=30&&bytes.Slice(12,4).SequenceEqual("VP8X"u8))
                return Size(1+bytes[24]+(bytes[25]<<8)+(bytes[26]<<16),1+bytes[27]+(bytes[28]<<8)+(bytes[29]<<16));
            if(bytes.Length>=30&&bytes.Slice(12,4).SequenceEqual("VP8 "u8)&&bytes.Slice(23,3).SequenceEqual(new byte[]{0x9d,1,0x2a}))
                return Size(BinaryPrimitives.ReadUInt16LittleEndian(bytes[26..])&0x3fff,BinaryPrimitives.ReadUInt16LittleEndian(bytes[28..])&0x3fff);
            if(bytes.Length>=25&&bytes.Slice(12,4).SequenceEqual("VP8L"u8)&&bytes[20]==0x2f)
            {var bits=BinaryPrimitives.ReadUInt32LittleEndian(bytes[21..]);return Size(1+(bits&0x3fff),1+((bits>>14)&0x3fff));}
        }
        return bytes.Length>=54&&bytes.StartsWith("BM"u8)&&BinaryPrimitives.ReadUInt32LittleEndian(bytes[2..])==bytes.Length&&
            BinaryPrimitives.ReadUInt32LittleEndian(bytes[14..])>=40&&Size(BinaryPrimitives.ReadInt32LittleEndian(bytes[18..]),Math.Abs((long)BinaryPrimitives.ReadInt32LittleEndian(bytes[22..])));
    }
}
