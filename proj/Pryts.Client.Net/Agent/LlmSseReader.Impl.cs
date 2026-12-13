//Impl: 聲明見 LlmSseReader.cs。
namespace Pryts.Client.Net.Agent;

using System.Text;

internal static partial class LlmSseReader{
	public static partial async Task<LlmSseEv?> ReadAsync(TextReader Reader, CT Ct){
		var Data = new StringBuilder();
		var HasData = false;
		str? EvName = null;

		// 1: 逐行讀, 直到遇到空行(事件邊界)或串流結束。
		while(true){
			var Line = await Reader.ReadLineAsync(Ct).ConfigureAwait(false);
			if(Line is null){
				// 串流結束時還沒有空行: 手上已有 data 就當最後一個事件, 否則整個串流結束。
				return HasData ? MkEv(EvName, Data) : null;
			}
			if(Line.Length == 0){
				// 空行是事件分隔符。連續空行直接跳過, 不算一個事件。
				if(HasData){
					return MkEv(EvName, Data);
				}
				continue;
			}
			// 以冒號開頭的是註釋行, 協議允許, 直接丟掉。
			if(Line[0] == ':'){
				continue;
			}
			// 2: 拆 `欄位: 值`。冒號後的第一個空格屬於分隔, 不是值的一部分。
			var Colon = Line.IndexOf(':');
			var Field = Colon < 0 ? Line : Line[..Colon];
			var Value = Colon < 0 ? "" : Line[(Colon + 1)..];
			if(Value.StartsWith(' ')){
				Value = Value[1..];
			}
			// 3: 只認 data 與 event; id／retry 對模型串流沒有語義。
			if(Field == "data"){
				if(HasData){
					Data.Append('\n');
				}
				Data.Append(Value);
				HasData = true;
			} else if(Field == "event"){
				EvName = Value;
			}
		}
	}

	[Doc("把累積的內容封成事件物件。")]
	private static partial LlmSseEv MkEv(str? EvName, StringBuilder Data){
		return new LlmSseEv{
			Event = EvName,
			Data = Data.ToString(),
		};
	}
}
