namespace Pryts.Test.Agent.Web;

using Pryts.Core.Agent;
using Pryts.Core.Tools;
using Tsinswreng.CsCore;

[Doc("""
假的工具上下文。

*為何要它*: Web 工具只讀 `IToolCtx.Perm`; 用具體的假物件就能分別驗證
「只讀模式放行」與其他情形, 不必先起一整套會話。
""")]
public class FakeToolCtx : IToolCtx{
	[Doc("會話 id; Web 工具不用它。")]
	public str SessId {get;set;} = "test-sess";

	[Doc("工作目錄; Web 工具不用它。")]
	public str Cwd {get;set;} = "";

	[Doc("權限模式; 預設完全權限。")]
	public EPermMode Perm {get;set;} = EPermMode.Full;
}
