namespace Pryts.Test.Agent.Web;

using Tsinswreng.CsTreeTest;

[Doc("""
Web 工具的測試類主檔: 只取被測對象、串起各分片。

*分片*: 抓取服務、HTML 轉文本、搜尋服務各一個檔案; 失敗時看用例名就知道是哪一層。
""")]
public partial class TestWebTools : Tester{
	[Doc("掛上各分片。")]
	public override void Init(){
		RegisterFetch();
		RegisterHtmlText();
		RegisterSearch();
	}
}
