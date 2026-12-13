namespace Pryts.Biz.Agent.Tools;

using Tsinswreng.CsCore;

[Doc("""
目錄遍歷的共用實現。

*哪些目錄跳過*：`bin`、`obj`、`.git`。前者是編譯產物、後者是版本庫內部資料，
對「找檔」與「搜內容」只有噪音；且它們常含成千上萬個檔案，不跳過會拖慢整體。

*為何不用 `Directory.EnumerateFiles(..., AllDirectories)`*：那個重載無法在遍歷時剪枝，
被跳過的目錄底下的檔案仍會被列舉出來；本類自己走棧，才能真的不進子樹。

*不保證順序*：呼叫方要排序就自己排；遍歷順序取決於檔案系統。
""")]
public static partial class FileWalk {
	[Doc("""
	一個被遍歷到的檔案。
	""")]
	public class WalkFile {
		[Doc("絕對路徑。")]
		public str Full {get;set;} = "";

		[Doc("相對根目錄的路徑，分隔符統一為 `/`；用於給模型看與比對 glob。")]
		public str Rel {get;set;} = "";
	}

	[Doc($$"""
	遞歸列舉根目錄底下的全部檔案。
	#Prm[{{nameof(Root)}}][根目錄的絕對路徑。]
	#Rtn[逐個檔案；無法讀取的目錄靜默略過，不中斷整個遍歷。]
	""")]
	public static partial IEnumerable<WalkFile> Enumerate(str Root);

	[Doc($$"""
	判斷目錄名是否在跳過清單裏。
	#Prm[{{nameof(Name)}}][目錄的短名。]
	#Rtn[為真時不進入該目錄。]
	""")]
	public static partial bool IsSkippedDir(str Name);
}
