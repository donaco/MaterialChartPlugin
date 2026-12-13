using System;
using System.Collections.Generic;
using System.IO;
using System.Xaml;

namespace MaterialChartPlugin.Models.Settings
{
	/// <summary>
	/// ファイルベースの設定プロバイダーです（MetroTrilithon.Desktop より内製化）。
	/// </summary>
	public class FileSettingsProvider : ISerializationProvider
	{
		private readonly string _path;
		private readonly object _sync = new object();
		private SortedDictionary<string, object> _settings = new SortedDictionary<string, object>();

		public bool IsLoaded { get; private set; }

		public FileSettingsProvider(string path)
		{
			_path = path;
		}

		public void SetValue<T>(string key, T value)
		{
			lock (_sync) { _settings[key] = value; }
		}

		public bool TryGetValue<T>(string key, out T value)
		{
			lock (_sync)
			{
				object obj;
				if (_settings.TryGetValue(key, out obj) && obj is T)
				{
					value = (T)obj;
					return true;
				}
			}
			value = default(T);
			return false;
		}

		public bool RemoveValue(string key)
		{
			lock (_sync) { return _settings.Remove(key); }
		}

		public void Save()
		{
			lock (_sync)
			{
				if (_settings.Count == 0) return;
				var dir = Path.GetDirectoryName(_path);
				if (dir == null) throw new DirectoryNotFoundException();
				if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);

				var temporaryPath = Path.Combine(dir, Path.GetRandomFileName());
				var temporaryFileCreated = false;
				try
				{
					using (var stream = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
					{
						temporaryFileCreated = true;
						XamlServices.Save(stream, _settings);
						stream.Flush(true);
					}

					if (File.Exists(_path))
						File.Replace(temporaryPath, _path, null);
					else
						File.Move(temporaryPath, _path);
				}
				finally
				{
					if (temporaryFileCreated && File.Exists(temporaryPath))
						File.Delete(temporaryPath);
				}
			}
		}

		public void Load()
		{
			lock (_sync)
			{
				if (File.Exists(_path))
				{
					using (var stream = new FileStream(_path, FileMode.Open, FileAccess.Read))
					{
						var source = XamlServices.Load(stream) as IDictionary<string, object>;
						_settings = source == null
							? new SortedDictionary<string, object>()
							: new SortedDictionary<string, object>(source);
					}
				}
				else
				{
					_settings = new SortedDictionary<string, object>();
				}
				IsLoaded = true;
			}
		}

		event EventHandler ISerializationProvider.Reloaded
		{
			add { }
			remove { }
		}
	}
}
