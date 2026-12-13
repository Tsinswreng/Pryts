namespace Pryts.Biz.Agent.Tools;

using Pryts.Core.Tools;

// 實現文件：只放 ToolOuts 的函數實現，聲明見 ToolOuts.cs。
public static partial class ToolOuts {
	public static partial ToolOut Ok(str Content) {
		return new ToolOut {
			Content = Content,
			IsError = false,
		};
	}

	public static partial ToolOut Err(str Message) {
		return new ToolOut {
			Content = Message,
			IsError = true,
		};
	}

	public static partial str TruncateLine(str Line, i32 MaxChars) {
		// 邊界：非正的上限沒有意義，直接原樣返回，避免 slice 越界。
		if (MaxChars <= 0 || Line.Length <= MaxChars) {
			return Line;
		}
		return string.Concat(Line.AsSpan(0, MaxChars), " …[line truncated]");
	}
}
