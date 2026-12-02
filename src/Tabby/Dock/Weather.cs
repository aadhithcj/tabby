using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Threading;
using Windows.Devices.Geolocation;

namespace Tabby.Dock;

public static class Weather
{
	private sealed record Cache(string Place, string Units, DateTime Fetched, string Json);

	private static readonly string CachePath;

	private static readonly HttpClient Http;

	private static readonly DispatcherTimer Every;

	private static DockSettings? _s;

	private static bool _busy;

	[CompilerGenerated]
	private static string Problem__BackingField;

	public static WeatherNow? Now { get; private set; }

	public static string Problem
	{
		[CompilerGenerated]
		get
		{
			return Problem__BackingField;
		}
		[CompilerGenerated]
		private set
		{
			Problem__BackingField = value;
		}
	}

	public static bool HasPlace
	{
		get
		{
			if ((_s?.WeatherLat).HasValue)
			{
				return _s.WeatherLon.HasValue;
			}
			return false;
		}
	}

	public static event Action? Changed;

	static Weather()
	{
		CachePath = Path.Combine(DataFolder.Path, "weather.json");
		Http = new HttpClient
		{
			Timeout = TimeSpan.FromSeconds(12L)
		};
		Every = new DispatcherTimer
		{
			Interval = TimeSpan.FromMinutes(30L)
		};
		Problem__BackingField = "";
		Http.DefaultRequestHeaders.UserAgent.ParseAdd("Tabby-Dock/1.0");
		Every.Tick += (object? _, EventArgs _) =>
		{
			Refresh();
		};
	}

	public static void Start(DockSettings s)
	{
		_s = s;
		if ((object)Now == null)
		{
			LoadCache();
		}
		if (!Every.IsEnabled)
		{
			Every.Start();
		}
		if ((object)Now == null || DateTime.Now - Now.Fetched > TimeSpan.FromMinutes(30L) || Now.Units != s.WeatherUnits || Now.Place != s.WeatherPlace)
		{
			Refresh();
		}
	}

	public static async Task Refresh()
	{
		if (_s == null || _busy)
		{
			return;
		}
		if (!HasPlace)
		{
			Problem = "Choose your city";
			Now = null;
			Changed?.Invoke();
			return;
		}
		_busy = true;
		try
		{
			string text = ((_s.WeatherUnits == "F") ? "&temperature_unit=fahrenheit&wind_speed_unit=mph" : "");
			string text2 = _s.WeatherLat.Value.ToString("0.####", CultureInfo.InvariantCulture);
			string text3 = _s.WeatherLon.Value.ToString("0.####", CultureInfo.InvariantCulture);
			string requestUri = "https://api.open-meteo.com/v1/forecast?latitude=" + text2 + "&longitude=" + text3 + "&current=temperature_2m,apparent_temperature,relative_humidity_2m,is_day,weather_code,wind_speed_10m&hourly=temperature_2m,weather_code,precipitation_probability,is_day&daily=weather_code,temperature_2m_max,temperature_2m_min,precipitation_probability_max&timezone=auto&forecast_days=7" + text;
			string json = await Http.GetStringAsync(requestUri);
			WeatherNow weatherNow = Parse(json, _s.WeatherPlace, DateTime.Now, _s.WeatherUnits);
			if ((object)weatherNow == null)
			{
				throw new InvalidDataException("Unexpected weather data");
			}
			Now = weatherNow;
			Problem = "";
			SaveCache(json, weatherNow);
		}
		catch (Exception ex)
		{
			bool flag = ((ex is HttpRequestException || ex is TaskCanceledException) ? true : false);
			Problem = (flag ? "No connection" : "Weather unavailable");
			if (!(ex is HttpRequestException) && !(ex is TaskCanceledException))
			{
				App.Log(ex);
			}
		}
		finally
		{
			_busy = false;
		}
		Changed?.Invoke();
	}

	public static async Task<List<WeatherPlace>> Search(string name)
	{
		List<WeatherPlace> list = new List<WeatherPlace>();
		name = name.Trim();
		if (name.Length < 2)
		{
			return list;
		}
		try
		{
			using JsonDocument jsonDocument = JsonDocument.Parse(await Http.GetStringAsync("https://geocoding-api.open-meteo.com/v1/search?count=6&language=en&format=json&name=" + Uri.EscapeDataString(name)));
			if (!jsonDocument.RootElement.TryGetProperty("results", out var value))
			{
				return list;
			}
			foreach (JsonElement item in value.EnumerateArray())
			{
				string n = item.GetProperty("name").GetString() ?? "";
				string detail = string.Join(", ", new string[2]
				{
					Str(item, "admin1"),
					Str(item, "country")
				}.Where((string x) => x.Length > 0 && x != n));
				list.Add(new WeatherPlace(n, detail, item.GetProperty("latitude").GetDouble(), item.GetProperty("longitude").GetDouble()));
			}
		}
		catch (Exception)
		{
		}
		return list;
	}

	public static async Task<WeatherPlace?> Locate()
	{
		_ = 1;
		try
		{
			if (await Geolocator.RequestAccessAsync() != GeolocationAccessStatus.Allowed)
			{
				return null;
			}
			BasicGeoposition position = (await new Geolocator
			{
				DesiredAccuracy = PositionAccuracy.Default
			}.GetGeopositionAsync(TimeSpan.FromMinutes(30L), TimeSpan.FromSeconds(10L))).Coordinate.Point.Position;
			return new WeatherPlace("Your location", "", Math.Round(position.Latitude, 3), Math.Round(position.Longitude, 3));
		}
		catch (Exception)
		{
			return null;
		}
	}

	public static void SetPlace(WeatherPlace place)
	{
		if (_s != null)
		{
			_s.WeatherPlace = place.Name;
			_s.WeatherLat = place.Lat;
			_s.WeatherLon = place.Lon;
			_s.Save();
			Now = null;
			Refresh();
		}
	}

	public static void SetUnits(string units)
	{
		if (_s != null && !(_s.WeatherUnits == units))
		{
			_s.WeatherUnits = units;
			_s.Save();
			Refresh();
		}
	}

	public static string Kind(int code)
	{
		switch (code)
		{
		case 0:
		case 1:
			return "clear";
		case 2:
			return "partly";
		case 3:
			return "cloudy";
		case 45:
		case 48:
			return "fog";
		case 51:
		case 53:
		case 55:
		case 56:
		case 57:
			return "drizzle";
		case 61:
		case 63:
		case 65:
		case 66:
		case 67:
		case 80:
		case 81:
		case 82:
			return "rain";
		case 71:
		case 73:
		case 75:
		case 77:
		case 85:
		case 86:
			return "snow";
		case 95:
		case 96:
		case 99:
			return "storm";
		default:
			return "cloudy";
		}
	}

	public static string Describe(int code)
	{
		switch (code)
		{
		case 0:
			return "Clear";
		case 1:
			return "Mostly clear";
		case 2:
			return "Partly cloudy";
		case 3:
			return "Cloudy";
		case 45:
		case 48:
			return "Fog";
		case 51:
		case 53:
		case 55:
			return "Drizzle";
		case 56:
		case 57:
			return "Freezing drizzle";
		case 61:
			return "Light rain";
		case 63:
			return "Rain";
		case 65:
			return "Heavy rain";
		case 66:
		case 67:
			return "Freezing rain";
		case 71:
		case 73:
		case 77:
			return "Snow";
		case 75:
			return "Heavy snow";
		case 80:
		case 81:
			return "Showers";
		case 82:
			return "Heavy showers";
		case 85:
		case 86:
			return "Snow showers";
		case 95:
			return "Thunderstorm";
		case 96:
		case 99:
			return "Storm and hail";
		default:
			return "";
		}
	}

	public static string Deg(double t)
	{
		return Math.Round(t).ToString("0", CultureInfo.CurrentCulture) + "°";
	}

	private static WeatherNow? Parse(string json, string place, DateTime fetched, string units)
	{
		using JsonDocument jsonDocument = JsonDocument.Parse(json);
		JsonElement rootElement = jsonDocument.RootElement;
		if (!rootElement.TryGetProperty("current", out var value) || !rootElement.TryGetProperty("hourly", out var value2) || !rootElement.TryGetProperty("daily", out var value3))
		{
			return null;
		}
		DateTime at = DateTime.Parse(value.GetProperty("time").GetString(), CultureInfo.InvariantCulture);
		List<DateTime> list = (from x in value2.GetProperty("time").EnumerateArray()
			select DateTime.Parse(x.GetString(), CultureInfo.InvariantCulture)).ToList();
		double[] array = Nums(value2, "temperature_2m");
		double[] array2 = Nums(value2, "weather_code");
		double[] array3 = Nums(value2, "precipitation_probability");
		double[] array4 = Nums(value2, "is_day");
		List<WeatherHour> list2 = new List<WeatherHour>();
		int val = list.FindIndex((DateTime t) => t > at.AddMinutes(-30.0));
		for (int num = Math.Max(0, val); num < list.Count; num++)
		{
			if (list2.Count >= 24)
			{
				break;
			}
			list2.Add(new WeatherHour(list[num], array[num], (int)array2[num], (int)array3[num], array4[num] > 0.0));
		}
		List<DateTime> source = (from x in value3.GetProperty("time").EnumerateArray()
			select DateTime.Parse(x.GetString(), CultureInfo.InvariantCulture)).ToList();
		double[] dMax = Nums(value3, "temperature_2m_max");
		double[] dMin = Nums(value3, "temperature_2m_min");
		double[] dCode = Nums(value3, "weather_code");
		double[] dRain = Nums(value3, "precipitation_probability_max");
		List<WeatherDay> days = source.Select((DateTime t, int i) => new WeatherDay(t, dMin[i], dMax[i], (int)dCode[i], (int)dRain[i])).ToList();
		return new WeatherNow(place, value.GetProperty("temperature_2m").GetDouble(), value.GetProperty("apparent_temperature").GetDouble(), value.GetProperty("weather_code").GetInt32(), value.GetProperty("is_day").GetInt32() > 0, (int)value.GetProperty("relative_humidity_2m").GetDouble(), value.GetProperty("wind_speed_10m").GetDouble(), list2, days, fetched, units);
	}

	private static double[] Nums(JsonElement e, string name)
	{
		if (!e.TryGetProperty(name, out var value))
		{
			return Array.Empty<double>();
		}
		return (from x in value.EnumerateArray()
			select (x.ValueKind != JsonValueKind.Number) ? 0.0 : x.GetDouble()).ToArray();
	}

	private static string Str(JsonElement e, string name)
	{
		if (!e.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.String)
		{
			return "";
		}
		return value.GetString() ?? "";
	}

	private static void LoadCache()
	{
		try
		{
			if (File.Exists(CachePath) && _s != null)
			{
				Cache cache = JsonSerializer.Deserialize<Cache>(File.ReadAllText(CachePath));
				if ((object)cache != null && !(cache.Place != _s.WeatherPlace))
				{
					Now = Parse(cache.Json, cache.Place, cache.Fetched, cache.Units);
				}
			}
		}
		catch (Exception)
		{
		}
	}

	private static void SaveCache(string json, WeatherNow now)
	{
		try
		{
			Directory.CreateDirectory(Path.GetDirectoryName(CachePath));
			File.WriteAllText(CachePath, JsonSerializer.Serialize(new Cache(now.Place, now.Units, now.Fetched, json)));
		}
		catch (Exception)
		{
		}
	}
}
