namespace Pryts.Test.Agent.Tools;

using Tsinswreng.CsTreeTest;

[Doc("""
本文件只測技能工具，且只有聲明；實現見 `TestSkill.Impl.cs`。
""")]
public partial class TestTools {
	[Doc("把本分片的用例掛到測試類的節點上。")]
	public partial void RegisterSkill();

	[Doc("不帶名稱時要列出所有技能的 name 與 description。")]
	public partial Task<nil> Skill_ListsAvailable(obj? O);

	[Doc("帶名稱時要載入正文，並附同目錄其他檔案的名字。")]
	public partial Task<nil> Skill_LoadsBodyAndFiles(obj? O);

	[Doc("找不到技能要回錯並列出可用名稱。")]
	public partial Task<nil> Skill_Unknown_ListsAvailable(obj? O);

	[Doc("`paths` 參數要能指定自訂技能根目錄。")]
	public partial Task<nil> Skill_PathsOverride(obj? O);
}
