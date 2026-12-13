namespace Pryts.Core.Agent;

using Pryts.Core.Infra.Json;
using Tsinswreng.CsCore;

[Doc("一個可選項。")]
public class AskOption : IAppSerializable{
	[Doc("選項文字, 顯示給人看。")]
	public str Label {get;set;} = "";
	[Doc("選項說明; 可空。")]
	public str? Description {get;set;}
}

[Doc("一次提問。")]
public class AskReq : IAppSerializable{
	[Doc("問題正文。")]
	public str Question {get;set;} = "";
	[Doc("可選項; 空清單表示要人自由輸入。")]
	public IList<AskOption> Options {get;set;} = [];
}

[Doc("一次回答。")]
public class AskAns : IAppSerializable{
	[Doc("選中的選項文字; 自由輸入時為空。")]
	public str? Selected {get;set;}
	[Doc("自由輸入的內容; 無則為空。")]
	public str? Custom {get;set;}
	[Doc("是否被跳過(無人回答或超時)。")]
	public bool Skipped {get;set;}
}

[Doc("""
向人提問的接縫。

*為何是接口*: 界面用對話框、無界面模式用標準輸入、ACP 可能用客戶端能力;
工具只認這個接縫, 不必知道自己活在哪個前端。
""")]
public interface IUserAsk{
	[Doc("提問並等待回答。無人可問時回 Skipped, 不要拋。")]
	Task<AskAns> Ask(AskReq Req, CT Ct);
}
