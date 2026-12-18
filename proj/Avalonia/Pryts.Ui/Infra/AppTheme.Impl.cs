namespace Pryts.Ui.Infra;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;

// 實現文件：只放 AppTheme 的函數實現，聲明見 AppTheme.cs。
public static partial class AppTheme {
	public static partial void EnsureApplied() {
		// 1: 沒有 Application（單元測試、設計時）就只設定常量，碰不到全域樣式表。
		var App = Application.Current;
		if (App is null || _Applied) {
			return;
		}
		_Applied = true;

		// 2: 深色變體。Fluent 主題會依這個變體挑對應的資源。
		App.RequestedThemeVariant = ThemeVariant.Dark;

		// 3: Fluent 主題的圓角資源一併歸零；有些模板直接吃這兩個資源，不會經過下面控件的 Setter。
		App.Resources["ControlCornerRadius"] = new CornerRadius(0);
		App.Resources["OverlayCornerRadius"] = new CornerRadius(0);

		// 3.5: 系統強調色資源。勾選框、焦點與部分選取高亮吃這組色，
		//      改過之後與 AppTheme.Accent／AccentBg 一致，不再出現 Fluent 預設藍。
		App.Resources["SystemAccentColor"] = Color.Parse("#2563EB");
		App.Resources["SystemAccentColorDark1"] = Color.Parse("#1D4ED8");
		App.Resources["SystemAccentColorDark2"] = Color.Parse("#1E40AF");
		App.Resources["SystemAccentColorDark3"] = Color.Parse("#172E7A");
		App.Resources["SystemAccentColorLight1"] = Color.Parse("#3B82F6");
		App.Resources["SystemAccentColorLight2"] = Color.Parse("#60A5FA");
		App.Resources["SystemAccentColorLight3"] = Color.Parse("#93C5FD");

		// 3.6: 輸入框提示文字。Fluent 預設再乘 0.5 透明度，會把已設好的高對比前景色壓暗。
		//      這裡把提示文字的不透明度拉回 1，實際顏色由 TextBox/ComboBox 樣式的 PlaceholderForeground 決定。
		App.Resources["TextControlPlaceholderOpacity"] = 1.0d;

		// 4: 全域樣式。只加一次，故不必擔心重複。
		//    先加一般按鈕與 hover，再加 Primary／Danger；後兩者選擇器更具體，會蓋過一般樣式。
		App.Styles.Add(BuildButtonStyle());
		App.Styles.Add(BuildButtonHoverStyle());
		App.Styles.Add(BuildButtonPressedStyle());
		App.Styles.Add(BuildPrimaryButtonStyle());
		App.Styles.Add(BuildPrimaryButtonHoverStyle());
		App.Styles.Add(BuildPrimaryButtonPressedStyle());
		App.Styles.Add(BuildDangerButtonStyle());
		App.Styles.Add(BuildDangerButtonHoverStyle());
		App.Styles.Add(BuildDangerButtonPressedStyle());
		App.Styles.Add(BuildButtonDisabledStyle());
		App.Styles.Add(BuildCheckBoxStyle());
		App.Styles.Add(BuildInputStyle());
		App.Styles.Add(BuildInputFocusStyle());
		App.Styles.Add(BuildComboStyle());
		App.Styles.Add(BuildComboFocusStyle());
		App.Styles.Add(BuildListItemStyle());
		App.Styles.Add(BuildListItemSelectedStyle());
		App.Styles.Add(BuildListItemHoverStyle());
		App.Styles.Add(BuildMenuStyle());
	}

	private static partial Style BuildButtonStyle() {
		return new Style(Selector => Selector.OfType<Button>()) {
			Setters = {
				// 按鈕本身撐滿父容器；內容依 ui-design 置中。列表列的按鈕另外明設 Left 或 Stretch。
				new Setter(Button.HorizontalAlignmentProperty, HorizontalAlignment.Stretch),
				new Setter(Button.HorizontalContentAlignmentProperty, HorizontalAlignment.Center),
				new Setter(Button.VerticalContentAlignmentProperty, VerticalAlignment.Center),
				// 去圓角與統一字距；相鄰按鈕因此可以無縫相接。
				new Setter(TemplatedControl.CornerRadiusProperty, new CornerRadius(0)),
				new Setter(Button.PaddingProperty, new Thickness(12, 6)),
				new Setter(Button.MinHeightProperty, ControlHeight),
				new Setter(Button.BackgroundProperty, InputBg),
				new Setter(Button.ForegroundProperty, TextPrimary),
				new Setter(Button.BorderBrushProperty, BorderColor),
			},
		};
	}

	private static partial Style BuildButtonHoverStyle() {
		return new Style(Selector => Selector.OfType<Button>().Class(":pointerover")) {
			Setters = {
				new Setter(Button.BackgroundProperty, HoverBg),
				new Setter(Button.ForegroundProperty, TextPrimary),
			},
		};
	}

	private static partial Style BuildButtonPressedStyle() {
		return new Style(Selector => Selector.OfType<Button>().Class(":pressed")) {
			Setters = {
				new Setter(Button.BackgroundProperty, SelectedBg),
				new Setter(Button.ForegroundProperty, TextPrimary),
			},
		};
	}

	private static partial Style BuildPrimaryButtonStyle() {
		return new Style(Selector => Selector.OfType<Button>().Class(Cls.Primary)) {
			Setters = {
				new Setter(Button.BackgroundProperty, AccentBg),
				new Setter(Button.ForegroundProperty, OnAccent),
				new Setter(Button.BorderBrushProperty, AccentBg),
				new Setter(Button.BorderThicknessProperty, new Thickness(0)),
			},
		};
	}

	private static partial Style BuildPrimaryButtonHoverStyle() {
		return new Style(Selector => Selector.OfType<Button>().Class(Cls.Primary).Class(":pointerover")) {
			Setters = {
				new Setter(Button.BackgroundProperty, AccentHoverBg),
				new Setter(Button.ForegroundProperty, OnAccent),
				new Setter(Button.BorderBrushProperty, AccentHoverBg),
			},
		};
	}

	private static partial Style BuildPrimaryButtonPressedStyle() {
		return new Style(Selector => Selector.OfType<Button>().Class(Cls.Primary).Class(":pressed")) {
			Setters = {
				new Setter(Button.BackgroundProperty, AccentPressedBg),
				new Setter(Button.ForegroundProperty, OnAccent),
				new Setter(Button.BorderBrushProperty, AccentPressedBg),
			},
		};
	}

	private static partial Style BuildDangerButtonStyle() {
		return new Style(Selector => Selector.OfType<Button>().Class(Cls.Danger)) {
			Setters = {
				new Setter(Button.BackgroundProperty, DangerBg),
				new Setter(Button.ForegroundProperty, OnAccent),
				new Setter(Button.BorderBrushProperty, DangerBg),
				new Setter(Button.BorderThicknessProperty, new Thickness(0)),
			},
		};
	}

	private static partial Style BuildDangerButtonHoverStyle() {
		return new Style(Selector => Selector.OfType<Button>().Class(Cls.Danger).Class(":pointerover")) {
			Setters = {
				new Setter(Button.BackgroundProperty, DangerHoverBg),
				new Setter(Button.ForegroundProperty, OnAccent),
				new Setter(Button.BorderBrushProperty, DangerHoverBg),
			},
		};
	}

	private static partial Style BuildDangerButtonPressedStyle() {
		return new Style(Selector => Selector.OfType<Button>().Class(Cls.Danger).Class(":pressed")) {
			Setters = {
				new Setter(Button.BackgroundProperty, DangerPressedBg),
				new Setter(Button.ForegroundProperty, OnAccent),
				new Setter(Button.BorderBrushProperty, DangerPressedBg),
			},
		};
	}

	private static partial Style BuildButtonDisabledStyle() {
		return new Style(Selector => Selector.OfType<Button>().Class(":disabled")) {
			Setters = {
				new Setter(Button.BackgroundProperty, CapsuleBg),
				new Setter(Button.ForegroundProperty, TextMuted),
				new Setter(Button.BorderBrushProperty, BorderColor),
				// Fluent 預設把停用控件整體降透明度；這裡保留一點層級但不再把文字淡到看不清。
				new Setter(Visual.OpacityProperty, 1.0),
			},
		};
	}

	private static partial Style BuildCheckBoxStyle() {
		return new Style(Selector => Selector.OfType<CheckBox>()) {
			Setters = {
				new Setter(TemplatedControl.ForegroundProperty, TextPrimary),
			},
		};
	}

	private static partial Style BuildInputStyle() {
		return new Style(Selector => Selector.OfType<TextBox>()) {
			Setters = {
				new Setter(TemplatedControl.CornerRadiusProperty, new CornerRadius(0)),
				new Setter(TextBox.PaddingProperty, new Thickness(8, 6)),
				new Setter(TextBox.MinHeightProperty, ControlHeight),
				new Setter(TextBox.BackgroundProperty, InputBg),
				new Setter(TextBox.ForegroundProperty, TextPrimary),
				new Setter(TextBox.BorderBrushProperty, BorderColor),
				new Setter(TextBox.BorderThicknessProperty, new Thickness(1)),
				// 提示文字原本交給 Fluent 主題的灰色；這裡改成本主題的輔助文字色，避免輸入前看不清。
				new Setter(TextBox.PlaceholderForegroundProperty, TextMuted),
				// 選取與游標使用強調色，讓編輯位置在深色底上更醒目。
				new Setter(TextBox.SelectionBrushProperty, AccentBg),
				new Setter(TextBox.SelectionForegroundBrushProperty, OnAccent),
				new Setter(TextBox.CaretBrushProperty, Accent),
			},
		};
	}

	private static partial Style BuildInputFocusStyle() {
		return new Style(Selector => Selector.OfType<TextBox>().Class(":focus")) {
			Setters = {
				new Setter(TextBox.BorderBrushProperty, Accent),
				new Setter(TextBox.BorderThicknessProperty, new Thickness(1)),
			},
		};
	}

	private static partial Style BuildComboStyle() {
		return new Style(Selector => Selector.OfType<ComboBox>()) {
			Setters = {
				new Setter(TemplatedControl.CornerRadiusProperty, new CornerRadius(0)),
				new Setter(ComboBox.PaddingProperty, new Thickness(8, 4)),
				new Setter(ComboBox.MinHeightProperty, ControlHeight),
				new Setter(ComboBox.BackgroundProperty, InputBg),
				new Setter(ComboBox.ForegroundProperty, TextPrimary),
				new Setter(ComboBox.BorderBrushProperty, BorderColor),
				new Setter(ComboBox.PlaceholderForegroundProperty, TextMuted),
			},
		};
	}

	private static partial Style BuildComboFocusStyle() {
		return new Style(Selector => Selector.OfType<ComboBox>().Class(":focus")) {
			Setters = {
				new Setter(ComboBox.BorderBrushProperty, Accent),
				new Setter(ComboBox.BorderThicknessProperty, new Thickness(1)),
			},
		};
	}

	private static partial Style BuildListItemStyle() {
		return new Style(Selector => Selector.OfType<ListBoxItem>()) {
			Setters = {
				new Setter(TemplatedControl.CornerRadiusProperty, new CornerRadius(0)),
				new Setter(ListBoxItem.PaddingProperty, new Thickness(4)),
				new Setter(ListBoxItem.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch),
				new Setter(ListBoxItem.BackgroundProperty, Brushes.Transparent),
			},
		};
	}

	private static partial Style BuildListItemSelectedStyle() {
		return new Style(Selector => Selector.OfType<ListBoxItem>().Class(":selected")) {
			Setters = {
				new Setter(ListBoxItem.BackgroundProperty, SelectedBg),
				new Setter(ListBoxItem.ForegroundProperty, TextPrimary),
				new Setter(ListBoxItem.BorderBrushProperty, Accent),
				new Setter(ListBoxItem.BorderThicknessProperty, new Thickness(3, 0, 0, 0)),
				new Setter(TemplatedControl.CornerRadiusProperty, new CornerRadius(0)),
			},
		};
	}

	private static partial Style BuildListItemHoverStyle() {
		return new Style(Selector => Selector.OfType<ListBoxItem>().Class(":pointerover")) {
			Setters = {
				new Setter(ListBoxItem.BackgroundProperty, HoverBg),
				new Setter(TemplatedControl.CornerRadiusProperty, new CornerRadius(0)),
			},
		};
	}

	private static partial Style BuildMenuStyle() {
		return new Style(Selector => Selector.OfType<MenuFlyoutPresenter>()) {
			Setters = {
				new Setter(TemplatedControl.CornerRadiusProperty, new CornerRadius(0)),
				new Setter(TemplatedControl.BorderThicknessProperty, new Thickness(1)),
				new Setter(TemplatedControl.BorderBrushProperty, BorderColor),
				new Setter(TemplatedControl.BackgroundProperty, PanelBg),
			},
		};
	}
}
