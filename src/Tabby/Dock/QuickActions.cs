using System.Threading.Tasks;
using Windows.Devices.Radios;

namespace Tabby.Dock;

public static class QuickActions
{
	public static async Task<bool> SetRadio(string id, bool on)
	{
		bool flag = await SystemState.SetRadioAsync((id == "wifi") ? RadioKind.WiFi : RadioKind.Bluetooth, on);
		if (!flag)
		{
			SystemState.Open((id == "wifi") ? "ms-settings:network-wifi" : "ms-settings:bluetooth");
		}
		return flag;
	}

	public static void Run(string id)
	{
		switch (id)
		{
		case "lock":
			SystemState.Lock();
			break;
		case "snip":
			SystemState.Open("ms-screenclip:");
			break;
		case "files":
			SystemState.Open("explorer.exe");
			break;
		case "settings":
			SystemState.Open("ms-settings:");
			break;
		case "project":
			SystemState.Project();
			break;
		case "nightlight":
			SystemState.Open("ms-settings:nightlight");
			break;
		case "hdr":
			SystemState.Open("ms-settings:display-advancedgraphics");
			break;
		case "rotation":
			SystemState.Open("ms-settings:display");
			break;
		}
	}
}
