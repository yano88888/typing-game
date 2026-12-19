using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;
using Debug = UnityEngine.Debug;

internal static class CreatorStorage
{
    private const string ManifestName = "project.json";
    private const string MediaDirectory = "media";
    private const string BackgroundPrefix = "background-";
    private const string SoundPrefix = "miss-";
    private const int MaxManifestBytes = 8 * 1024 * 1024;
    private const int MaxImageBytes = 16 * 1024 * 1024;
    private const int MaxAudioBytes = 20 * 1024 * 1024;
    private const int MaxImageSide = 4096;

    private static readonly object StorageLock = new object();
    private static readonly HashSet<string> SessionImports = new HashSet<string>();

    private static string RootDirectory => Path.Combine(Application.persistentDataPath, "TypingCreator");

    public static CreatorProject NewProject() => new CreatorProject
    {
        id = Guid.NewGuid().ToString("N"),
        title = "新しい問題集",
    };

    public static IReadOnlyList<CreatorProject> ListProjects()
    {
        lock (StorageLock)
        {
            var projects = new List<CreatorProject>();
            if (!Directory.Exists(RootDirectory))
            {
                return projects;
            }

            EnsureLocalExistingPath(RootDirectory);
            foreach (string directory in Directory.EnumerateDirectories(RootDirectory))
            {
                string id = Path.GetFileName(directory);
                if (!IsId(id))
                {
                    continue;
                }

                try
                {
                    CreatorProject project = ReadProject(directory, id);
                    if (project != null)
                    {
                        projects.Add(project);
                    }
                }
                catch (Exception error) when (IsStorageError(error))
                {
                    Debug.LogWarning("問題集の保存データを読めませんでした。 " + error.Message);
                }
            }

            projects.Sort((left, right) =>
            {
                int order = StringComparer.CurrentCultureIgnoreCase.Compare(left.title, right.title);
                return order != 0 ? order : StringComparer.Ordinal.Compare(left.id, right.id);
            });
            return projects;
        }
    }

    public static void Save(CreatorProject project)
    {
        lock (StorageLock)
        {
            ValidateProject(project);
            ValidateAsset(project, project.backgroundFile, BackgroundPrefix);
            ValidateAsset(project, project.missSoundFile, SoundPrefix);

            byte[] content = Encoding.UTF8.GetBytes(JsonUtility.ToJson(project, true));
            if (content.Length > MaxManifestBytes)
            {
                throw new InvalidDataException("問題集のデータが大きすぎます。");
            }

            string directory = EnsureProjectDirectory(project.id);
            string destination = Path.Combine(directory, ManifestName);
            string temporary = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    output.Write(content, 0, content.Length);
                    output.Flush(true);
                }

                if (File.Exists(destination))
                {
                    EnsureLocalExistingPath(destination);
                    File.Replace(temporary, destination, null);
                }
                else
                {
                    File.Move(temporary, destination);
                }
            }
            finally
            {
                TryDeleteFile(temporary);
            }
        }
    }

    public static void Delete(CreatorProject project)
    {
        lock (StorageLock)
        {
            string directory = GetProjectDirectory(project);
            if (!Directory.Exists(directory))
            {
                return;
            }

            EnsureLocalExistingPath(directory);
            string retired = Path.Combine(RootDirectory, "_deleted-" + Guid.NewGuid().ToString("N"));
            Directory.Move(directory, retired);
            try
            {
                string media = Path.Combine(retired, MediaDirectory);
                if (Directory.Exists(media))
                {
                    EnsureLocalExistingPath(media);
                    foreach (string file in Directory.EnumerateFiles(media))
                    {
                        if (IsManagedAssetName(Path.GetFileName(file)))
                        {
                            File.Delete(file);
                        }
                    }
                    Directory.Delete(media);
                }
                File.Delete(Path.Combine(retired, ManifestName));
                Directory.Delete(retired);
            }
            catch (Exception error) when (IsStorageError(error))
            {
                Debug.LogWarning("問題集は一覧から削除されました。一部のファイルを削除できませんでした。 " + error.Message);
            }
        }
    }

    public static string BrowseBackground() => OpenFile(
        "背景画像を選ぶ",
        "背景画像 (*.png;*.jpg;*.jpeg)\0*.png;*.jpg;*.jpeg\0\0");

    public static string BrowseSound() => OpenFile(
        "ミス音を選ぶ",
        "効果音 (*.wav;*.ogg;*.mp3)\0*.wav;*.ogg;*.mp3\0\0");

    public static string ImportBackground(CreatorProject project, string sourcePath) =>
        ImportAsset(project, sourcePath, BackgroundPrefix, MaxImageBytes);

    public static string ImportSound(CreatorProject project, string sourcePath) =>
        ImportAsset(project, sourcePath, SoundPrefix, MaxAudioBytes);

    public static string GetAssetPath(CreatorProject project, string fileName)
    {
        if (!IsId(project?.id) || !IsManagedAssetName(fileName))
        {
            return null;
        }

        string path = Path.Combine(GetProjectDirectory(project), MediaDirectory, fileName);
        try
        {
            return IsLocalExistingPath(path) && File.Exists(path) ? path : null;
        }
        catch (Exception error) when (IsStorageError(error))
        {
            return null;
        }
    }

    public static void DiscardImport(CreatorProject project, string fileName)
    {
        lock (StorageLock)
        {
            string path = GetAssetPath(project, fileName);
            if (path == null || !SessionImports.Contains(path))
            {
                return;
            }

            try
            {
                CreatorProject saved = ReadProject(GetProjectDirectory(project), project.id);
                if (saved?.backgroundFile == fileName || saved?.missSoundFile == fileName)
                {
                    return;
                }

                File.Delete(path);
                SessionImports.Remove(path);
            }
            catch (Exception error) when (IsStorageError(error))
            {
                Debug.LogWarning("未保存の素材を片付けられませんでした。 " + error.Message);
            }
        }
    }

    private static CreatorProject ReadProject(string directory, string id)
    {
        EnsureLocalExistingPath(directory);
        string path = Path.Combine(directory, ManifestName);
        if (!File.Exists(path))
        {
            return null;
        }

        EnsureLocalExistingPath(path);
        if (new FileInfo(path).Length > MaxManifestBytes)
        {
            throw new InvalidDataException("問題集のデータが大きすぎます。");
        }

        CreatorProject project = JsonUtility.FromJson<CreatorProject>(File.ReadAllText(path));
        ValidateProject(project);
        if (!string.Equals(project.id, id, StringComparison.Ordinal))
        {
            throw new InvalidDataException("問題集の保存先が一致しません。");
        }

        return project;
    }

    private static void ValidateProject(CreatorProject project)
    {
        if (!IsId(project?.id))
        {
            throw new InvalidDataException("問題集の識別子が無効です。");
        }
        if (string.IsNullOrWhiteSpace(project.title) || project.title.Length > 120)
        {
            throw new InvalidDataException("問題集の名前は1～120文字で入力してください。");
        }
        if (project.timeSeconds < 1 || project.timeSeconds > 3600)
        {
            throw new InvalidDataException("制限時間は1～3600秒で入力してください。");
        }
        if (project.questions == null)
        {
            throw new InvalidDataException("問題の一覧がありません。");
        }
    }

    private static void ValidateAsset(CreatorProject project, string fileName, string prefix)
    {
        if (!string.IsNullOrEmpty(fileName)
            && (!fileName.StartsWith(prefix, StringComparison.Ordinal) || GetAssetPath(project, fileName) == null))
        {
            throw new InvalidDataException("保存する素材が見つかりません。素材を選び直してください。");
        }
    }

    private static string ImportAsset(CreatorProject project, string sourcePath, string prefix, int maxBytes)
    {
        if (string.IsNullOrWhiteSpace(sourcePath))
        {
            throw new ArgumentException("素材のファイルを選んでください。", nameof(sourcePath));
        }

        lock (StorageLock)
        {
            GetProjectDirectory(project);
            string source = Path.GetFullPath(sourcePath);
            string extension = Path.GetExtension(source).ToLowerInvariant();
            if (extension == ".jpeg")
            {
                extension = ".jpg";
            }
            if (!IsExtension(prefix, extension))
            {
                throw new InvalidDataException("このファイル形式は使えません。");
            }
            EnsureLocalExistingPath(source);

            using (var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                if (input.Length == 0 || input.Length > maxBytes)
                {
                    throw new InvalidDataException("素材が空か、ファイルサイズの上限を超えています。");
                }
                ValidateMediaHeader(input, extension);
                input.Position = 0;

                string directory = Path.Combine(EnsureProjectDirectory(project.id), MediaDirectory);
                EnsureLocalDirectory(directory);
                string fileName = prefix + Guid.NewGuid().ToString("N") + extension;
                string path = Path.Combine(directory, fileName);
                try
                {
                    using (var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        input.CopyTo(output);
                    }
                }
                catch
                {
                    TryDeleteFile(path);
                    throw;
                }
                SessionImports.Add(path);
                return fileName;
            }
        }
    }

    private static void ValidateMediaHeader(Stream input, string extension)
    {
        using (var reader = new BinaryReader(input, Encoding.UTF8, true))
        {
            if (extension == ".png")
            {
                byte[] header = reader.ReadBytes(24);
                if (header.Length != 24 || header[0] != 0x89 || !StartsWithAscii(header, 1, "PNG\r\n\u001a\n")
                    || !StartsWithAscii(header, 12, "IHDR") || ReadUInt32(header, 8) != 13)
                {
                    throw new InvalidDataException("PNG画像を読み取れません。");
                }
                ValidateImageDimensions(ReadUInt32(header, 16), ReadUInt32(header, 20));
                return;
            }
            if (extension == ".jpg")
            {
                ValidateJpegDimensions(reader);
                return;
            }

            byte[] bytes = reader.ReadBytes(12);
            bool valid = extension == ".wav"
                ? StartsWithAscii(bytes, 0, "RIFF") && StartsWithAscii(bytes, 8, "WAVE")
                : extension == ".ogg"
                    ? StartsWithAscii(bytes, 0, "OggS")
                    : StartsWithAscii(bytes, 0, "ID3") || (bytes.Length >= 2 && bytes[0] == 0xff && (bytes[1] & 0xe0) == 0xe0);
            if (!valid)
            {
                throw new InvalidDataException("効果音ファイルを読み取れません。");
            }
        }
    }

    private static void ValidateJpegDimensions(BinaryReader reader)
    {
        Stream input = reader.BaseStream;
        if (reader.ReadByte() != 0xff || reader.ReadByte() != 0xd8)
        {
            throw new InvalidDataException("JPEG画像を読み取れません。");
        }

        while (input.Position < input.Length && reader.ReadByte() == 0xff)
        {
            byte marker;
            do
            {
                marker = reader.ReadByte();
            } while (marker == 0xff);

            if (marker == 0xd9 || marker == 0xda)
            {
                break;
            }
            if (marker == 1 || (marker >= 0xd0 && marker <= 0xd7))
            {
                continue;
            }

            int length = ReadUInt16(reader);
            if (length < 2 || input.Position + length - 2 > input.Length)
            {
                break;
            }
            if (marker >= 0xc0 && marker <= 0xcf && marker != 0xc4 && marker != 0xc8 && marker != 0xcc && length >= 8)
            {
                reader.ReadByte();
                int height = ReadUInt16(reader);
                int width = ReadUInt16(reader);
                ValidateImageDimensions((uint)width, (uint)height);
                return;
            }
            input.Position += length - 2;
        }
        throw new InvalidDataException("JPEG画像を読み取れません。");
    }

    private static void ValidateImageDimensions(uint width, uint height)
    {
        if (width == 0 || height == 0 || width > MaxImageSide || height > MaxImageSide)
        {
            throw new InvalidDataException("背景画像は幅・高さとも4096ピクセル以内にしてください。");
        }
    }

    private static int ReadUInt16(BinaryReader reader) => (reader.ReadByte() << 8) | reader.ReadByte();

    private static uint ReadUInt32(byte[] bytes, int offset) =>
        ((uint)bytes[offset] << 24) | ((uint)bytes[offset + 1] << 16) | ((uint)bytes[offset + 2] << 8) | bytes[offset + 3];

    private static bool StartsWithAscii(byte[] bytes, int start, string expected)
    {
        if (bytes.Length - start < expected.Length)
        {
            return false;
        }
        for (int i = 0; i < expected.Length; i++)
        {
            if (bytes[start + i] != expected[i])
            {
                return false;
            }
        }
        return true;
    }

    private static string GetProjectDirectory(CreatorProject project)
    {
        if (!IsId(project?.id))
        {
            throw new InvalidDataException("問題集の識別子が無効です。");
        }
        return Path.Combine(RootDirectory, project.id);
    }

    private static string EnsureProjectDirectory(string id)
    {
        EnsureLocalDirectory(RootDirectory);
        string directory = Path.Combine(RootDirectory, id);
        EnsureLocalDirectory(directory);
        return directory;
    }

    private static bool IsId(string id) => Guid.TryParseExact(id, "N", out Guid guid) && guid.ToString("N") == id;

    private static bool IsExtension(string prefix, string extension) => prefix == BackgroundPrefix
        ? extension == ".png" || extension == ".jpg"
        : extension == ".wav" || extension == ".ogg" || extension == ".mp3";

    private static bool IsManagedAssetName(string name)
    {
        if (string.IsNullOrEmpty(name))
        {
            return false;
        }
        string prefix = name.StartsWith(BackgroundPrefix, StringComparison.Ordinal) ? BackgroundPrefix : SoundPrefix;
        if (!name.StartsWith(prefix, StringComparison.Ordinal) || name.Length != prefix.Length + 36)
        {
            return false;
        }
        return IsId(name.Substring(prefix.Length, 32)) && IsExtension(prefix, name.Substring(prefix.Length + 32));
    }

    private static void EnsureLocalExistingPath(string path)
    {
        if (!IsLocalExistingPath(path))
        {
            throw new InvalidDataException("ローカルドライブ上の通常のファイルまたはフォルダーを使ってください。");
        }
    }

    private static void EnsureLocalDirectory(string path)
    {
        if (!CheckLocalPath(path, true))
        {
            throw new InvalidDataException("問題集をローカルドライブ上に保存できません。");
        }
    }

    private static bool IsLocalExistingPath(string path) => CheckLocalPath(path, false);

    private static bool CheckLocalPath(string path, bool createDirectories)
    {
        string fullPath = Path.GetFullPath(path);
        string root = Path.GetPathRoot(fullPath);
        if (root.StartsWith("\\\\", StringComparison.Ordinal)
            || (root.Length == 3 && root[1] == ':' && new DriveInfo(root).DriveType == DriveType.Network))
        {
            return false;
        }

        string current = root;
        foreach (string part in fullPath.Substring(root.Length).Split(
                     new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar },
                     StringSplitOptions.RemoveEmptyEntries))
        {
            current = Path.Combine(current, part);
            FileAttributes attributes;
            try
            {
                attributes = File.GetAttributes(current);
            }
            catch (FileNotFoundException) when (createDirectories)
            {
                attributes = Directory.CreateDirectory(current).Attributes;
            }
            if ((attributes & FileAttributes.ReparsePoint) != 0
                || (createDirectories && (attributes & FileAttributes.Directory) == 0))
            {
                return false;
            }
        }
        return true;
    }

    private static bool IsStorageError(Exception error) =>
        error is IOException || error is UnauthorizedAccessException || error is InvalidDataException || error is ArgumentException;

    private static void TryDeleteFile(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception error) when (IsStorageError(error))
        {
            Debug.LogWarning("一時ファイルを削除できませんでした。 " + error.Message);
        }
    }

    private static string OpenFile(string title, string filter)
    {
        if (Application.platform != RuntimePlatform.WindowsPlayer && Application.platform != RuntimePlatform.WindowsEditor)
        {
            throw new PlatformNotSupportedException("素材のファイル選択はWindowsで利用できます。");
        }

        const int bufferLength = 32768;
        const uint explorer = 0x80000;
        const uint fileMustExist = 0x1000;
        const uint pathMustExist = 0x800;
        const uint preserveCurrentDirectory = 0x8;
        const uint hideReadOnly = 0x4;
        IntPtr filterPointer = IntPtr.Zero;
        IntPtr titlePointer = IntPtr.Zero;
        IntPtr buffer = IntPtr.Zero;
        try
        {
            filterPointer = Marshal.StringToHGlobalUni(filter);
            titlePointer = Marshal.StringToHGlobalUni(title);
            buffer = Marshal.AllocHGlobal(bufferLength * sizeof(char));
            Marshal.WriteInt16(buffer, 0);
            using (Process process = Process.GetCurrentProcess())
            {
                var dialog = new OpenFileName
                {
                    size = (uint)Marshal.SizeOf<OpenFileName>(),
                    owner = process.MainWindowHandle,
                    filter = filterPointer,
                    filterIndex = 1,
                    file = buffer,
                    maxFile = bufferLength,
                    title = titlePointer,
                    flags = explorer | fileMustExist | pathMustExist | preserveCurrentDirectory | hideReadOnly,
                };
                if (GetOpenFileNameW(ref dialog))
                {
                    return Marshal.PtrToStringUni(buffer);
                }
                if (CommDlgExtendedError() != 0)
                {
                    throw new IOException("ファイル選択画面を開けませんでした。");
                }
                return "";
            }
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
            Marshal.FreeHGlobal(titlePointer);
            Marshal.FreeHGlobal(filterPointer);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct OpenFileName
    {
        public uint size;
        public IntPtr owner;
        public IntPtr instance;
        public IntPtr filter;
        public IntPtr customFilter;
        public uint maxCustomFilter;
        public uint filterIndex;
        public IntPtr file;
        public uint maxFile;
        public IntPtr fileTitle;
        public uint maxFileTitle;
        public IntPtr initialDirectory;
        public IntPtr title;
        public uint flags;
        public ushort fileOffset;
        public ushort fileExtension;
        public IntPtr defaultExtension;
        public IntPtr customData;
        public IntPtr hook;
        public IntPtr templateName;
        public IntPtr reservedPointer;
        public uint reserved;
        public uint flagsEx;
    }

    [DllImport("comdlg32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetOpenFileNameW(ref OpenFileName dialog);

    [DllImport("comdlg32.dll", ExactSpelling = true)]
    private static extern uint CommDlgExtendedError();
}
