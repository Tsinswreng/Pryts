//Impl: 聲明見 SkillRoots.cs。
namespace Pryts.Biz.Agent.Skills;

using Pryts.Core;

public static partial class SkillRoots{
	public static partial IList<str> Resolve(str Cwd, IList<str>? Explicit){
		var CwdFull = Normalize(Cwd, AppContext.BaseDirectory) ?? Cwd;

		// 1: 顯式 paths 優先。呼叫方給了就照給的用, 不再猜。
		if(Explicit is { Count: > 0 }){
			var R = new List<str>();
			foreach(var Raw in Explicit){
				var One = Normalize(Raw, CwdFull);
				if(One is not null){
					R.Add(One);
				}
			}
			if(R.Count > 0){
				return R;
			}
		}

		// 2: 環境變數。部署時用它把技能目錄指到共用位置。
		var Env = Environment.GetEnvironmentVariable(EnvVar);
		if(!str.IsNullOrWhiteSpace(Env)){
			var R = new List<str>();
			foreach(var Raw in Env.Split(System.IO.Path.PathSeparator)){
				var One = Normalize(Raw, CwdFull);
				if(One is not null){
					R.Add(One);
				}
			}
			if(R.Count > 0){
				return R;
			}
		}

		// 3: 由 cwd 向上找。找到一個就停: 工作區根只有一個, 再往上找會撈到別的專案。
		var Up = FindUpwards(CwdFull);
		return Up is null ? [] : [Up];
	}

	public static partial str? FindUpwards(str Cwd){
		var Dir = Normalize(Cwd, AppContext.BaseDirectory);
		if(Dir is null){
			return null;
		}
		// 候選包含 cwd 本身; 故迴圈上限是 MaxLevelsUp 層祖先。
		for(var Level = 0; Level <= MaxLevelsUp && Dir is not null; Level++){
			var Candidate = System.IO.Path.Combine(Dir, AgentsDirName, SkillsDirName);
			if(Directory.Exists(Candidate)){
				return System.IO.Path.GetFullPath(Candidate);
			}
			Dir = System.IO.Path.GetDirectoryName(Dir);
		}
		return null;
	}

	public static partial str? Normalize(str Path, str Cwd){
		if(str.IsNullOrWhiteSpace(Path)){
			return null;
		}
		try{
			// 設定裡常見帶引號或首尾空白; 一併清掉。
			return System.IO.Path.GetFullPath(Path.Trim().Trim('"'), Cwd);
		} catch(Exception Ex) when (
			Ex is ArgumentException
			or NotSupportedException
			or PathTooLongException
		){
			AppLog.Warn($"技能根目錄 '{Path}' 不是合法路徑, 已跳過: {Ex.Message}");
			return null;
		}
	}
}
