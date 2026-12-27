using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace Sa.Core.Tests;

/// <summary>시험 하나의 임시 폴더 — 끝나면 지운다. 시험은 진짜 프로젝트를 쓰지 않는다(지어낸 폴더뿐이다).</summary>
public sealed class Bench : IDisposable
{
    public Bench()
    {
        Work = Path.Combine(Path.GetTempPath(), "ked-story-assets-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Work);
    }

    public string Work { get; }

    public void Dispose()
    {
        try
        {
            Directory.Delete(Work, recursive: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // 임시 폴더다 — 못 지워도 시험의 답은 같다.
        }
    }
}

/// <summary>
/// 지어낸 프로젝트 — 꼴만 본뜬 것이다. 인물 · 그림의 이름은 지어낸 것이고, 그림은 한 가지 색의 작은 PNG다.
/// 화면의 시험(Sa.App.Tests)도 이 파일을 그대로 쓴다.
/// </summary>
public static class FakeProject
{
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    /// <summary>빈 프로젝트 — 프로젝트 파일만 있다(<c>assets/</c>는 재료를 넣을 때 생긴다).</summary>
    public static string Make(string work, string folder = "지어낸-작품", string? name = "지어낸 작품")
    {
        string project = Path.Combine(work, folder);
        Directory.CreateDirectory(project);
        var manifest = new
        {
            format = "ked-project/2", projectId = Guid.NewGuid().ToString("N"), name,
            template = new { id = "ked-template-classic", version = "1.0.0", fingerprint = new string('a', 64), contentVersion = 1, saveVersion = 1 }
        };
        File.WriteAllText(Path.Combine(project, AssetProject.FileName), System.Text.Json.JsonSerializer.Serialize(manifest), Utf8);
        return project;
    }

    /// <summary>표정 하나 — <c>assets/portraits/&lt;인물&gt;/&lt;옷&gt;/&lt;파일 이름&gt;.png</c>. 파일 이름은 적은 그대로 쓴다("2"도 "02"도).</summary>
    public static string AddExpression(string project, string character, string outfit, string fileName, int width = 166, int height = 184)
        => AddPng(project, $"{AssetProject.AssetsFolder}/{AssetProject.PortraitsFolder}/{character}/{outfit}/{fileName}.png", width, height);

    /// <summary>그림 하나 — <c>assets/&lt;종류&gt;/&lt;이름&gt;.png</c>. 이름에 <c>/</c>를 넣으면 하위 폴더다.</summary>
    public static string AddPicture(string project, string kindFolder, string key, int width = 192, int height = 108)
        => AddPng(project, $"{AssetProject.AssetsFolder}/{kindFolder}/{key}.png", width, height);

    /// <summary>소리 하나 — <c>assets/audio/&lt;이름&gt;&lt;확장자&gt;</c>. 바이트를 주지 않으면 플레이어가 읽는 짧은 WAV(PCM 16비트 · 모노)다.</summary>
    public static string AddSound(string project, string name, byte[]? bytes = null, string extension = ".wav")
        => AddBytes(project, $"{AssetProject.AssetsFolder}/{AssetProject.AudioFolder}/{name}{extension}", bytes ?? FakeWav.Make());

    /// <summary>아무 바이트 — 프로젝트에서 본 자리(<c>/</c>로 잇는다)에.</summary>
    public static string AddBytes(string project, string relative, byte[] bytes)
    {
        string file = PathOf(project, relative);
        File.WriteAllBytes(file, bytes);
        return file;
    }

    /// <summary>인물 파일 — 글을 그대로 쓴다(깨진 글도 넣을 수 있다).</summary>
    public static string AddCharacterFile(string project, string character, string json)
        => AddFile(project, $"{AssetProject.AssetsFolder}/{AssetProject.PortraitsFolder}/{character}/{AssetProject.CharacterFileName}", json);

    /// <summary>값을 맞춘 인물 파일.</summary>
    public static string AddTunedCharacterFile(string project, string character, string scale = "0.5", string offset = "[0, 200]")
        => AddCharacterFile(project, character, $"{{ \"format\": \"{CharacterFile.Format}\", \"scale\": {scale}, \"offset\": {offset} }}");

    /// <summary>이모지의 움직임 파일(<c>game/emojis.json</c>) — 이모지마다 리그 하나, 리그가 쓰는 그림의 이름만 적는다.</summary>
    public static string AddEmojiMotions(string project, params string[] sprites)
    {
        string emojis = string.Join(",\n", sprites.Select(sprite => $"    {{ \"name\": \"{sprite}\", \"rigs\": [ {{ \"name\": \"a\", \"sprite\": \"{sprite}\" }} ] }}"));
        return AddFile(project, $"{AssetProject.GameFolder}/{AssetProject.EmojisFileName}", $"{{\n  \"schema\": \"emojis/2\",\n  \"emojis\": [\n{emojis}\n  ]\n}}\n");
    }

    /// <summary>
    /// 그림을 바꿔 끼우는 이모지 하나의 움직임 파일 — 리그의 기본 그림은 <paramref name="first"/>, 클립의 sprite 채널이 <paramref name="swaps"/>로 바꾼다.
    /// </summary>
    public static string AddSwappingEmojiMotions(string project, string first, params string[] swaps)
    {
        string keys = string.Join(", ", swaps.Select((sprite, index) => $"{{ \"f\": {(index + 1) * 4}, \"s\": \"{sprite}\" }}"));
        return AddFile(project, $"{AssetProject.GameFolder}/{AssetProject.EmojisFileName}", $$"""
            {
              "schema": "emojis/2",
              "emojis": [
                { "name": "swap", "main": "main",
                  "rigs": [ { "name": "a", "sprite": "{{first}}" } ],
                  "clips": [ { "name": "main", "length": 30, "tracks": [
                    { "rig": "a", "channel": "alpha", "keys": [ { "f": 0, "v": 1 } ] },
                    { "rig": "a", "channel": "sprite", "keys": [ {{keys}} ] } ] } ] }
              ]
            }
            """);
    }

    /// <summary>아무 파일 — 프로젝트에서 본 자리(<c>/</c>로 잇는다)에 글을 쓴다.</summary>
    public static string AddFile(string project, string relative, string text = "")
    {
        string file = PathOf(project, relative);
        File.WriteAllText(file, text, Utf8);
        return file;
    }

    private static string AddPng(string project, string relative, int width, int height)
    {
        string file = PathOf(project, relative);
        File.WriteAllBytes(file, FakePng.Make(width, height));
        return file;
    }

    private static string PathOf(string project, string relative)
    {
        string file = Path.Combine(project, relative.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        return file;
    }
}

/// <summary>
/// 가짜 휴지통 — 진짜 휴지통을 쓰지 않는다. 보낸 파일 · 폴더를 시험의 임시 폴더 안 <c>bin/</c>으로 옮겨 두고, 무엇을 보냈는지 적는다.
/// <see cref="Problem"/>이면 보내지 못한 것으로 답하고 그대로 둔다.
/// </summary>
public sealed class FakeBin(string work)
{
    public string Folder { get; } = Path.Combine(work, "bin-" + Guid.NewGuid().ToString("N")[..8]);

    /// <summary>보낸 것 — 보낸 차례로(원래의 자리).</summary>
    public List<string> Trashed { get; } = [];

    public string? Problem { get; set; }

    public string? Trash(string path)
    {
        if (Problem is not null)
        {
            return Problem;
        }

        if (!File.Exists(path) && !Directory.Exists(path))
        {
            return $"없는 파일이다 — {path}";
        }

        Directory.CreateDirectory(Folder);
        string target = Path.Combine(Folder, $"{Trashed.Count}-{Path.GetFileName(path)}");

        if (Directory.Exists(path))
        {
            Directory.Move(path, target);
        }
        else
        {
            File.Move(path, target);
        }

        Trashed.Add(path);
        return null;
    }

    /// <summary>휴지통만 있는 바깥 — 코어의 시험이 넘긴다(탐색기 · Story Tools · 플레이어는 쓰지 않는다).</summary>
    public IOutside AsOutside() => new BinOnly(this);

    private sealed class BinOnly(FakeBin bin) : IOutside
    {
        public string? Reveal(FolderSpot spot) => "쓰지 않는다";

        public string? OpenStoryTools(string path, string? line = null) => "쓰지 않는다";

        public string? FindPlayer(out string why)
        {
            why = "쓰지 않는다";
            return null;
        }

        public string? StartPlayer(string player, IReadOnlyList<string> arguments) => "쓰지 않는다";

        public string? Trash(string path) => bin.Trash(path);
    }
}

/// <summary>
/// WAV를 시험 안에서 짓는다 — 소리는 고요(0)다. 견본이나 다른 작품의 소리를 쓰지 않는다.
/// 형식 · 비트 · 덩어리를 골라 플레이어가 받는 것과 받지 않는 것을 모두 지을 수 있다.
/// </summary>
public static class FakeWav
{
    /// <summary>
    /// WAV 하나. <paramref name="format"/> 1 PCM · 3 부동소수 · 2 압축(ADPCM 등 — 플레이어가 받지 않는다).
    /// <paramref name="extensible"/>이면 넓힌 형식(0xFFFE)으로 싸고 진짜 형식은 하위 형식에 둔다.
    /// <paramref name="withData"/>가 거짓이면 소리 덩어리를 빼고, <paramref name="padChunk"/>면 그 앞에 쓸데없는 덩어리(LIST)를 끼운다.
    /// </summary>
    public static byte[] Make(
        int format = 1, int bits = 16, int channels = 1, int sampleRate = 22050, int frames = 2205,
        bool extensible = false, bool withData = true, bool padChunk = false)
    {
        int blockAlign = Math.Max(1, bits / 8) * channels;
        using MemoryStream body = new();
        using BinaryWriter write = new(body);

        write.Write("WAVE"u8);

        if (padChunk)
        {
            write.Write("LIST"u8);
            write.Write(5);
            write.Write("hello"u8);
            write.Write((byte)0);   // 홀수 길이를 채운다
        }

        write.Write("fmt "u8);
        write.Write(extensible ? 40 : 16);
        write.Write((ushort)(extensible ? 0xFFFE : format));
        write.Write((ushort)channels);
        write.Write(sampleRate);
        write.Write(sampleRate * blockAlign);
        write.Write((ushort)blockAlign);
        write.Write((ushort)bits);

        if (extensible)
        {
            write.Write((ushort)22);        // 넓힌 부분의 길이
            write.Write((ushort)bits);      // 쓰는 비트
            write.Write(0);                 // 채널 배치
            write.Write((ushort)format);    // 하위 형식(GUID)의 앞 두 바이트
            write.Write(new byte[14]);
        }

        if (withData)
        {
            write.Write("data"u8);
            write.Write(frames * blockAlign);
            write.Write(new byte[frames * blockAlign]);
        }

        byte[] content = body.ToArray();
        using MemoryStream file = new();
        file.Write("RIFF"u8);
        file.Write(BitConverter.GetBytes(content.Length));
        file.Write(content);
        return file.ToArray();
    }
}

/// <summary>진짜로 열리는 작은 PNG를 짓는다 — 한 가지 색(RGBA). 화면을 그림으로 뽑을 때 Skia가 이것을 푼다.</summary>
public static class FakePng
{
    private static readonly uint[] CrcTable = BuildCrcTable();

    public static byte[] Make(int width, int height, uint rgba = 0x7FA8C8FF)
    {
        // 한 줄 = 필터 바이트(0) + 화소 넷씩.
        byte[] row = new byte[1 + (width * 4)];

        for (int x = 0; x < width; x++)
        {
            BinaryPrimitives.WriteUInt32BigEndian(row.AsSpan(1 + (x * 4), 4), rgba);
        }

        using MemoryStream packed = new();

        using (ZLibStream zlib = new(packed, CompressionLevel.Fastest, leaveOpen: true))
        {
            for (int y = 0; y < height; y++)
            {
                zlib.Write(row);
            }
        }

        byte[] header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(0, 4), width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4, 4), height);
        header[8] = 8;  // 채널마다 8비트
        header[9] = 6;  // RGBA

        using MemoryStream png = new();
        png.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
        WriteChunk(png, "IHDR", header);
        WriteChunk(png, "IDAT", packed.ToArray());
        WriteChunk(png, "IEND", []);
        return png.ToArray();
    }

    private static void WriteChunk(Stream stream, string type, byte[] data)
    {
        Span<byte> number = stackalloc byte[4];
        byte[] name = Encoding.ASCII.GetBytes(type);

        BinaryPrimitives.WriteInt32BigEndian(number, data.Length);
        stream.Write(number);
        stream.Write(name);
        stream.Write(data);

        BinaryPrimitives.WriteUInt32BigEndian(number, Crc(name, data));
        stream.Write(number);
    }

    private static uint Crc(byte[] name, byte[] data)
    {
        uint crc = 0xFFFFFFFF;

        foreach (byte value in name.Concat(data))
        {
            crc = CrcTable[(crc ^ value) & 0xFF] ^ (crc >> 8);
        }

        return crc ^ 0xFFFFFFFF;
    }

    private static uint[] BuildCrcTable()
    {
        uint[] table = new uint[256];

        for (uint n = 0; n < 256; n++)
        {
            uint c = n;

            for (int k = 0; k < 8; k++)
            {
                c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1;
            }

            table[n] = c;
        }

        return table;
    }
}

public static class OriginFixture
{
    public const string Night = "assets/backgrounds/night.png";
    public const string Mina = "assets/portraits/mina/";
    public const string One = Mina + "a/01.png", Two = Mina + "a/02.png", Three = Mina + "a/03.png";
    public const string Settings = Mina + "character.json";
    public static string Fixture(string path) => Path.Combine(AppContext.BaseDirectory, "R04", path);
    public static string Copy(Bench bench, string variant = "original")
    {
        string root = FakeProject.Make(bench.Work, variant);
        string source = Fixture(variant);
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
            FakeProject.AddBytes(root, Path.GetRelativePath(source, file), File.ReadAllBytes(file));
        return root;
    }

    public static void Reapply(string root)
    {
        var receipt = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(
            Directory.GetFiles(Fixture(""), "*.source.json").Single()))!.AsObject();
        receipt.Remove("format");
        receipt["target"] = Night;
        FakeProject.AddFile(root, "ked-sources.json", System.Text.Json.JsonSerializer.Serialize(
            new { format = "ked-sources/2", credits = new[] { receipt } }));
    }
}
