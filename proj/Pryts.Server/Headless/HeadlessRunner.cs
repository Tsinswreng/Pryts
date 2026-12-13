namespace Pryts.Server.Headless;

using Pryts.Core.Agent;
using Pryts.Core.Session;
using Tsinswreng.CsCore;

[Doc($$"""
無界面模式的主體：跑一輪或列出會話，並把結果轉成退出碼。

*不碰 HTTP／ACP*: 只依賴 {{nameof(IAgentSvc)}} 與 {{nameof(ISessionStore)}}，
故與宿主完全無關；測試可以用假服務直接跑這一層。
""")]
public partial class HeadlessRunner {
	[Doc("會話儲存。")]
	public ISessionStore Store { get; set; }

	[Doc("會話服務；`--list` 不需要它，故可為 null。")]
	public IAgentSvc? Agent { get; set; }

	[Doc("輸出端。")]
	public HeadlessOutput Output { get; set; }

	[Doc("建構子；三個依賴都不可為 null。")]
	public partial HeadlessRunner(ISessionStore Store, IAgentSvc? Agent, HeadlessOutput Output);

	[Doc($$"""
	跑一輪。
	#Prm[{{nameof(Args)}}][已解析的參數。]
	#Rtn[退出碼；0 成功、1 失敗、2 參數或會話有問題。]
	""")]
	public partial Task<i32> RunAsync(HeadlessArgs Args, CT Ct);

	[Doc("列出會話；每行一個。")]
	public partial Task<i32> ListAsync(HeadlessArgs Args, CT Ct);

	[Doc("刪除一個會話；不存在回退出碼 2。")]
	public partial Task<i32> DeleteAsync(HeadlessArgs Args, CT Ct);
}
