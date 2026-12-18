using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Ini
{
	/// <summary>
	/// Sehr einfacher INI-Leser/Schreiber. Frueher ueber kernel32-P/Invoke
	/// (GetPrivateProfileString) - das laeuft nur unter Windows.
	/// </summary>
	public class IniFile
	{
		public string path;

		public IniFile(string INIPath)
		{
			path = INIPath;
		}

		public void IniWriteValue(string Section, string Key, string Value)
		{
			var lines = File.Exists(path) ? new List<string>(File.ReadAllLines(path)) : new List<string>();
			var sectionStart = -1;
			var sectionEnd = lines.Count;

			for (var i = 0; i < lines.Count; i++)
			{
				var line = lines[i].Trim();
				if (line.StartsWith("[") && line.EndsWith("]"))
				{
					if (sectionStart >= 0)
					{
						sectionEnd = i;
						break;
					}
					if (string.Equals(line.Substring(1, line.Length - 2).Trim(), Section, StringComparison.OrdinalIgnoreCase))
						sectionStart = i;
				}
			}

			if (sectionStart < 0)
			{
				lines.Add($"[{Section}]");
				lines.Add($"{Key}={Value}");
			}
			else
			{
				var replaced = false;
				for (var i = sectionStart + 1; i < sectionEnd; i++)
				{
					var idx = lines[i].IndexOf('=');
					if (idx < 0)
						continue;
					if (string.Equals(lines[i].Substring(0, idx).Trim(), Key, StringComparison.OrdinalIgnoreCase))
					{
						lines[i] = $"{Key}={Value}";
						replaced = true;
						break;
					}
				}
				if (!replaced)
					lines.Insert(sectionEnd, $"{Key}={Value}");
			}

			File.WriteAllLines(path, lines);
		}

		public string IniReadValue(string Section, string Key)
		{
			if (!File.Exists(path))
				return "";

			var inSection = false;
			foreach (var raw in File.ReadAllLines(path))
			{
				var line = raw.Trim();
				if (line.Length == 0 || line.StartsWith(";") || line.StartsWith("#"))
					continue;

				if (line.StartsWith("[") && line.EndsWith("]"))
				{
					inSection = string.Equals(line.Substring(1, line.Length - 2).Trim(), Section, StringComparison.OrdinalIgnoreCase);
					continue;
				}

				if (!inSection)
					continue;

				var idx = line.IndexOf('=');
				if (idx < 0)
					continue;

				if (string.Equals(line.Substring(0, idx).Trim(), Key, StringComparison.OrdinalIgnoreCase))
					return line.Substring(idx + 1).Trim();
			}

			return "";
		}
	}
}
