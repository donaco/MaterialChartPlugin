using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reactive.Linq;
using System.Text.Json;
using Grabacr07.KanColleViewer.Composition;
using Grabacr07.KanColleWrapper;
using MaterialChartPlugin.Models.Settings;
using Newtonsoft.Json.Linq;

namespace MaterialChartPlugin.Models
{
	public sealed class SenkaLog : IDisposable
	{
		private static readonly TimeZoneInfo JapanTime = TimeZoneInfo.FindSystemTimeZoneById("Tokyo Standard Time");
		private readonly MaterialChartPlugin plugin;
		private readonly object gate = new();
		private readonly IDisposable subscription;
		private List<SenkaEvent> events = new();
		private string memberId;
		private int? lastAdmiralExperience;
		private long pendingBattleExperience;
		private bool failed;
		private bool warnedBeforePort;

		public event Action Changed;

		public bool IsAvailable
		{
			get { lock (gate) return memberId != null && !failed; }
		}

		public SenkaLog(MaterialChartPlugin plugin)
		{
			this.plugin = plugin;
			subscription = KanColleClient.Current.Proxy.ApiSessionSource
				.Where(session => IsObservedPath(session.Request.PathAndQuery))
				.Subscribe(HandleSession);
		}

		private static bool IsObservedPath(string path) =>
			path == "/kcsapi/api_port/port" || path == "/kcsapi/api_req_map/next"
			|| path == "/kcsapi/api_req_sortie/battleresult"
			|| path == "/kcsapi/api_req_combined_battle/battleresult"
			|| path == "/kcsapi/api_req_battle_midnight/battleresult"
			|| path == "/kcsapi/api_req_quest/clearitemget";

		private void HandleSession(ApiSession session)
		{
			bool changed = false;
			try
			{
				var root = JObject.Parse(session.Response.Body);
				var data = root["api_data"] as JObject ?? throw new InvalidDataException("api_data がありません。");
				lock (gate)
				{
					if (failed) return;
					var now = DateTimeOffset.UtcNow;
					if (session.Request.PathAndQuery == "/kcsapi/api_port/port")
					{
						var basic = data["api_basic"] as JObject ?? throw new InvalidDataException("提督情報がありません。");
						var id = basic["api_member_id"]?.ToString();
						if (string.IsNullOrEmpty(id) || id.Any(c => c < '0' || c > '9'))
							throw new InvalidDataException("提督 ID が不正です。");
						var experience = ReadNonNegativeInt(basic["api_experience"], "api_experience");
						if (memberId != id) Load(id);
						if (failed) return;
						if (lastAdmiralExperience.HasValue)
						{
							long gained = (long)experience - lastAdmiralExperience.Value;
							if (gained < pendingBattleExperience)
							{
								Notify("戦果の推定値について", "提督経験値の増加量が記録済みの戦闘経験値より少ないため、引き継ぎ戦果は正確ではない可能性があります。");
							}
							else if (gained > pendingBattleExperience)
							{
								events.Add(new SenkaEvent { Time = now, Kind = SenkaEventKind.OtherExperience, Value = gained - pendingBattleExperience });
							}
						}
						lastAdmiralExperience = experience;
						pendingBattleExperience = 0;
						Save();
						changed = true;
					}
					else
					{
						if (memberId == null)
						{
							if (!warnedBeforePort)
							{
								warnedBeforePort = true;
								Notify("戦果の記録について", "提督情報を取得する前の戦果は記録できません。母港を表示してください。");
							}
							return;
						}

						var path = session.Request.PathAndQuery;
						if (path.EndsWith("/battleresult", StringComparison.Ordinal))
						{
							var exp = ReadNonNegativeInt(data["api_get_exp"], "api_get_exp");
							var exmapToken = data["api_get_exmap_rate"];
							int? exmap = exmapToken == null || exmapToken.Type == JTokenType.Null
								? null : ReadExmapRate(exmapToken);
							events.Add(new SenkaEvent { Time = now, Kind = SenkaEventKind.BattleExperience, Value = exp });
							if (exmap.HasValue)
								events.Add(new SenkaEvent { Time = now, Kind = SenkaEventKind.ExtraOperation, Value = exmap.Value });
							pendingBattleExperience += exp;
							changed = true;
						}
						else if (path == "/kcsapi/api_req_map/next" && data["api_get_eo_rate"] != null)
						{
							var eo = ReadNonNegativeInt(data["api_get_eo_rate"], "api_get_eo_rate");
							events.Add(new SenkaEvent { Time = now, Kind = SenkaEventKind.ExtraOperation, Value = eo });
							changed = true;
						}
						else if (path == "/kcsapi/api_req_quest/clearitemget")
						{
							var bonuses = data["api_bounus"] ?? data["api_bonus"];
							if (bonuses != null && bonuses.Type != JTokenType.Array)
								throw new InvalidDataException("任務報酬の形式が不正です。");
							if (bonuses is JArray array)
							{
								long total = 0;
								foreach (var bonus in array)
								{
									if (bonus["api_type"]?.Value<int>() == 18)
										total += ReadNonNegativeInt(bonus["api_count"], "api_count");
								}
								if (total > 0)
								{
									events.Add(new SenkaEvent { Time = now, Kind = SenkaEventKind.Special, Value = total });
									changed = true;
								}
							}
						}
						if (changed) Save();
					}
				}
			}
			catch (Exception ex) when (ex is IOException || ex is InvalidDataException || ex is UnauthorizedAccessException || ex is JsonException
				|| ex is Newtonsoft.Json.JsonException || ex is FormatException || ex is InvalidOperationException
				|| ex is OverflowException || ex is ArgumentException)
			{
				lock (gate) failed = true;
				Notify("戦果の記録を停止しました", $"戦果データの読み込み・保存または API の解析に失敗しました。元のファイルは保持します。{ex.Message}");
				System.Diagnostics.Debug.WriteLine(ex);
				changed = true;
			}
			if (changed) Changed?.Invoke();
		}

		private static int ReadNonNegativeInt(JToken token, string name)
		{
			if (token == null || token.Type != JTokenType.Integer)
				throw new InvalidDataException($"{name} が不正です。");
			var value = token.Value<int>();
			if (value < 0) throw new InvalidDataException($"{name} が負数です。");
			return value;
		}

		private static int ReadExmapRate(JToken token)
		{
			if (token.Type == JTokenType.Integer)
				return ReadNonNegativeInt(token, "api_get_exmap_rate");
			if (token.Type == JTokenType.String && int.TryParse(token.Value<string>(),
				System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var value))
				return value;
			throw new InvalidDataException("api_get_exmap_rate が不正です。");
		}

		private string FilePath(string id) => Path.Combine(SettingsProviders.DataDirectoryPath, $"senka-{id}.json");

		private void Load(string id)
		{
			var path = FilePath(id);
			var state = File.Exists(path)
				? JsonSerializer.Deserialize<SenkaState>(File.ReadAllText(path)) ?? throw new InvalidDataException("戦果履歴が空です。")
				: new SenkaState();
			if (state.Events == null || state.PendingBattleExperience < 0 || state.LastAdmiralExperience < 0
				|| state.Events.Any(e => e == null || e.Value < 0 || !Enum.IsDefined(e.Kind) || e.Time == default)
				|| state.Events.Zip(state.Events.Skip(1), (a, b) => a.Time > b.Time).Any(outOfOrder => outOfOrder))
				throw new InvalidDataException("戦果履歴の形式が不正です。");
			events = state.Events;
			lastAdmiralExperience = state.LastAdmiralExperience;
			pendingBattleExperience = state.PendingBattleExperience;
			memberId = id;
			warnedBeforePort = false;
		}

		private void Save()
		{
			var directory = SettingsProviders.DataDirectoryPath;
			Directory.CreateDirectory(directory);
			var path = FilePath(memberId);
			var temporary = Path.Combine(directory, Path.GetRandomFileName());
			try
			{
				var state = new SenkaState { Events = events, LastAdmiralExperience = lastAdmiralExperience, PendingBattleExperience = pendingBattleExperience };
				using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
				{
					JsonSerializer.Serialize(stream, state);
					stream.Flush(true);
				}
				File.Move(temporary, path, true);
			}
			finally
			{
				if (File.Exists(temporary)) File.Delete(temporary);
			}
		}

		private void Notify(string title, string message) => plugin.InvokeNotifyRequested(
			new NotifyEventArgs("MaterialChartPlugin.Senka", title, message));

		public SenkaEvent[] GetEvents()
		{
			lock (gate) return events.ToArray();
		}

		public void Dispose() => subscription.Dispose();

		public static DateTime ToJapanTime(DateTimeOffset time) => TimeZoneInfo.ConvertTime(time, JapanTime).DateTime;

		public static DateTime OperationMonth(DateTime japanTime, int cutoffHour)
		{
			var month = new DateTime(japanTime.Year, japanTime.Month, 1);
			return japanTime >= month.AddMonths(1).AddDays(-1).AddHours(cutoffHour) ? month.AddMonths(1) : month;
		}
	}

	public enum SenkaEventKind { BattleExperience, ExtraOperation, Special, OtherExperience }

	public sealed class SenkaEvent
	{
		public DateTimeOffset Time { get; set; }
		public SenkaEventKind Kind { get; set; }
		public long Value { get; set; }
	}

	public sealed class SenkaState
	{
		public List<SenkaEvent> Events { get; set; } = new();
		public int? LastAdmiralExperience { get; set; }
		public long PendingBattleExperience { get; set; }
	}
}
