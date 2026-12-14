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

		// 4: 全域樣式。只加一次，故不必擔心重複。
		App.Styles.Add(BuildButtonStyle());
		App.Styles.Add(BuildInputStyle());
		App.Styles.Add(BuildComboStyle());
		App.Styles.Add(BuildListItemStyle());
		App.Styles.Add(BuildListItemSelectedStyle());
		App.Styles.Add(BuildListItemHoverStyle());
		App.Styles.Add(BuildMenuStyle());
	}

	private static partial Style BuildButtonStyle() {
		return new Style(Selector => Selector.OfType<Button>()) {
			Setters = {
				// 撐滿父容器：水平方向不留空隙，內容也置中撐滿。
				new Setter(Button.HorizontalAlignmentProperty, HorizontalAlignment.Stretch),
				new Setter(Button.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch),
				new Setter(Button.VerticalContentAlignmentProperty, VerticalAlignment.Center),
				// 去圓角與統一字距；相鄰按鈕因此可以無縫相接。
				new Setter(TemplatedControl.CornerRadiusProperty, new CornerRadius(0)),
				new Setter(Button.PaddingProperty, new Thickness(12, 6)),
				new Setter(Button.MinHeightProperty, ControlHeight),
				new Setter(Button.BackgroundProperty, InputBg),
				new Setter(Button.ForegroundProperty, TextPrimary),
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
