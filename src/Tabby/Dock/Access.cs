using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;

namespace Tabby.Dock;

public static class Access
{
	private sealed class Entry
	{
		public Action? Invoke;

		public Func<string?>? Name;

		public ButtonPeer? Peer;
	}

	public sealed class WindowPeer(Window owner, Func<bool>? offscreen = null) : WindowAutomationPeer(owner)
	{
		protected override List<AutomationPeer>? GetChildrenCore()
		{
			return Children(Owner, text: true);
		}

		protected override bool IsOffscreenCore()
		{
			Func<bool>? func = offscreen;
			if (func == null || !func())
			{
				return base.IsOffscreenCore();
			}
			return true;
		}
	}

	private sealed class ButtonPeer : FrameworkElementAutomationPeer, IInvokeProvider
	{
		public ButtonPeer(FrameworkElement owner)
			: base(owner)
		{
		}

		protected override AutomationControlType GetAutomationControlTypeCore()
		{
			return AutomationControlType.Button;
		}

		protected override string GetClassNameCore()
		{
			return "Button";
		}

		protected override string GetNameCore()
		{
			return NameOf((FrameworkElement)Owner);
		}

		protected override bool IsContentElementCore()
		{
			return true;
		}

		protected override bool IsControlElementCore()
		{
			return true;
		}

		protected override List<AutomationPeer>? GetChildrenCore()
		{
			return Children(Owner, text: false);
		}

		public override object? GetPattern(PatternInterface pattern)
		{
			if (pattern != PatternInterface.Invoke)
			{
				return base.GetPattern(pattern);
			}
			return this;
		}

		public void Invoke()
		{
			if (!IsEnabled())
			{
				throw new ElementNotEnabledException();
			}
			if (!Buttons.TryGetValue((FrameworkElement)Owner, out Entry value))
			{
				return;
			}
			Action act = value.Invoke;
			if (act == null)
			{
				return;
			}
			Owner.Dispatcher.BeginInvoke(DispatcherPriority.Input, (Action)(() =>
			{
				try
				{
					act();
				}
				catch (Exception ex)
				{
					App.Log(ex);
				}
			}));
		}
	}

	private static readonly ConditionalWeakTable<FrameworkElement, Entry> Buttons = new ConditionalWeakTable<FrameworkElement, Entry>();

	public static void Button(FrameworkElement element, Action invoke)
	{
		Buttons.GetOrCreateValue(element).Invoke = invoke;
	}

	public static void Name(FrameworkElement element, Func<string?> name)
	{
		Buttons.GetOrCreateValue(element).Name = name;
	}

	private static List<AutomationPeer>? Children(DependencyObject parent, bool text)
	{
		List<AutomationPeer> list = new List<AutomationPeer>();
		Collect(parent, list, text);
		if (list.Count != 0)
		{
			return list;
		}
		return null;
	}

	private static void Collect(DependencyObject parent, List<AutomationPeer> list, bool text)
	{
		int childrenCount = VisualTreeHelper.GetChildrenCount(parent);
		for (int i = 0; i < childrenCount; i++)
		{
			DependencyObject child = VisualTreeHelper.GetChild(parent, i);
			if (child is UIElement { Visibility: not Visibility.Visible })
			{
				continue;
			}
			if (child is FrameworkElement frameworkElement && Buttons.TryGetValue(frameworkElement, out Entry value) && value.Invoke != null)
			{
				Entry entry = value;
				list.Add(entry.Peer ?? (entry.Peer = new ButtonPeer(frameworkElement)));
			}
			else if ((child is TextBoxBase || child is PasswordBox || child is RangeBase || child is ButtonBase) ? true : false)
			{
				AutomationPeer automationPeer = UIElementAutomationPeer.CreatePeerForElement((UIElement)child);
				if (automationPeer != null)
				{
					list.Add(automationPeer);
				}
			}
			else if (child is TextBlock textBlock)
			{
				if (text && Clean(textBlock.Text).Length > 0)
				{
					AutomationPeer automationPeer2 = UIElementAutomationPeer.CreatePeerForElement(textBlock);
					if (automationPeer2 != null)
					{
						list.Add(automationPeer2);
					}
				}
			}
			else
			{
				Collect(child, list, text);
			}
		}
	}

	private static string NameOf(FrameworkElement e)
	{
		if (Buttons.TryGetValue(e, out Entry value))
		{
			string text = value.Name?.Invoke();
			if (text != null && text.Length > 0)
			{
				return Clean(text);
			}
		}
		string name = AutomationProperties.GetName(e);
		if (!string.IsNullOrWhiteSpace(name))
		{
			return Clean(name);
		}
		object toolTip = e.ToolTip;
		DependencyObject dependencyObject;
		string text4;
		if (!(toolTip is string text2))
		{
			if (toolTip is ToolTip { Content: var content })
			{
				if (!(content is string text3))
				{
					if (!(content is DependencyObject root))
					{
						dependencyObject = (DependencyObject)toolTip;
						goto IL_00c8;
					}
					text4 = Texts(root, ", ");
				}
				else
				{
					text4 = text3;
				}
			}
			else
			{
				dependencyObject = toolTip as DependencyObject;
				if (dependencyObject != null)
				{
					goto IL_00c8;
				}
				text4 = "";
			}
		}
		else
		{
			text4 = text2;
		}
		goto IL_00df;
		IL_00df:
		string text5 = text4;
		if (text5.Length <= 0)
		{
			return Texts(e, " ");
		}
		return text5;
		IL_00c8:
		text4 = Texts(dependencyObject, ", ");
		goto IL_00df;
	}

	private static string Texts(DependencyObject root, string separator)
	{
		List<string> parts = new List<string>();
		Walk(root);
		return string.Join(separator, parts);
		void Walk(DependencyObject d)
		{
			if (!(d is UIElement { Visibility: not Visibility.Visible }))
			{
				if (d is TextBlock textBlock)
				{
					string text = Clean(textBlock.Text);
					if (text.Length > 0)
					{
						parts.Add(text);
					}
				}
				else
				{
					int childrenCount = VisualTreeHelper.GetChildrenCount(d);
					if (childrenCount <= 0)
					{
						foreach (DependencyObject item in LogicalTreeHelper.GetChildren(d).OfType<DependencyObject>())
						{
							Walk(item);
						}
						return;
					}
					for (int i = 0; i < childrenCount; i++)
					{
						Walk(VisualTreeHelper.GetChild(d, i));
					}
				}
			}
		}
	}

	private static string Clean(string? s)
	{
		if (string.IsNullOrEmpty(s))
		{
			return "";
		}
		StringBuilder stringBuilder = new StringBuilder(s.Length);
		foreach (char c in s)
		{
			if (c >= '\ue000' && c <= '\uf8ff')
			{
				continue;
			}
			if (char.IsWhiteSpace(c))
			{
				if (stringBuilder.Length > 0)
				{
					if (stringBuilder[stringBuilder.Length - 1] != ' ')
					{
						stringBuilder.Append(' ');
					}
				}
			}
			else
			{
				stringBuilder.Append(c);
			}
		}
		return stringBuilder.ToString().Trim();
	}
}
