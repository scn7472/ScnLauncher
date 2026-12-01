using System;
using System.IO;
using System.Windows.Media;
using ScnLauncher.Models;
using ScnLauncher.Services;

namespace ScnLauncher.ViewModels
{
    /// <summary>One icon tile (or the drop-position gap).</summary>
    public class AppItemViewModel : ObservableObject
    {
        /// <summary>Label under the icon.</summary>
        public string Name { get; set; } = "";
        /// <summary>File path, folder path or <c>shell:</c> parsing name.</summary>
        public string Path { get; set; } = "";
        /// <summary>What <see cref="Path"/> points to.</summary>
        public AppKind Kind { get; set; }
        /// <summary>Shell icon, null if missing.</summary>
        public ImageSource? Icon { get; set; }
        /// <summary>True for the thin drop-position marker.</summary>
        public bool IsGap { get; set; }
        /// <summary>True when the target cannot be found.</summary>
        public bool IsMissing { get; set; }

        /// <summary>Tile width in DIPs.</summary>
        public double TileWidth => IsGap ? 10 : 76;

        /// <summary>Settings DTO. Kind is written only for folders and shell items.</summary>
        public AppDto ToDto() => new AppDto
        {
            Name = Name,
            Path = Path,
            Kind = Kind == AppKind.File ? null : Kind.ToString()
        };

        /// <summary>Drop-position marker.</summary>
        public static AppItemViewModel Gap() => new AppItemViewModel { IsGap = true };

        /// <summary>From a dropped file or folder path.</summary>
        public static AppItemViewModel FromFile(string file)
        {
            if (Directory.Exists(file))
                return Create(FolderName(file), file, AppKind.Folder);
            var storePath = file;
            var name = System.IO.Path.GetFileNameWithoutExtension(file);
            if (file.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
            {
                var r = ShortcutResolver.Resolve(file);
                if (r is { IsSimpleExeLink: true })
                    storePath = r.TargetPath;
            }
            return Create(name, storePath, AppKind.File);
        }

        /// <summary>From a virtual shell item (Recycle Bin, This PC...) read from a drop.</summary>
        public static AppItemViewModel FromShell(ShellDropItem item)
        {
            var p = item.ParsingName;
            if (!p.StartsWith("::", StringComparison.Ordinal) && (File.Exists(p) || Directory.Exists(p)))
                return FromFile(p);
            return Create(item.DisplayName, ShellItems.Prefix + p, AppKind.Shell);
        }

        /// <summary>From settings. Kind is inferred from the path when absent (pre-3.0 files).</summary>
        public static AppItemViewModel FromDto(AppDto dto)
        {
            var kind = AppKinds.Resolve(dto.Kind, dto.Path);
            var name = dto.Name;
            if (string.IsNullOrEmpty(name))
                name = kind == AppKind.Folder ? FolderName(dto.Path)
                     : kind == AppKind.Shell ? dto.Path
                     : System.IO.Path.GetFileNameWithoutExtension(dto.Path);
            return Create(name, dto.Path, kind);
        }

        static AppItemViewModel Create(string name, string path, AppKind kind)
        {
            bool exists = !string.IsNullOrEmpty(path) && (
                kind == AppKind.Folder ? Directory.Exists(path)
                : kind == AppKind.Shell ? ShellItems.Exists(path)
                : File.Exists(path));
            return new AppItemViewModel
            {
                Name = name,
                Path = path,
                Kind = kind,
                IsMissing = !exists,
                Icon = exists ? IconLoader.For(path, kind) : null
            };
        }

        static string FolderName(string path)
        {
            var n = System.IO.Path.GetFileName(path.TrimEnd('\\', '/'));
            return string.IsNullOrEmpty(n) ? path : n;
        }
    }
}
