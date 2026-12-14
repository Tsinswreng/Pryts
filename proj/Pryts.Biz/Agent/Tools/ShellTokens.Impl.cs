namespace Pryts.Biz.Agent.Tools;

// 實現文件：只放 ShellTokens 的函數實現，聲明見 ShellTokens.cs。
public static partial class ShellTokens {
	public static partial IList<str> Split(str Command) {
		var Tokens = new List<str>();
		var Current = new System.Text.StringBuilder();
		var Quote = '\0';
		var Has = false;

		void Flush() {
			if (!Has) {
				return;
			}
			Tokens.Add(Current.ToString());
			Current.Clear();
			Has = false;
		}

		for (var i = 0; i < Command.Length; i++) {
			var C = Command[i];
			if (Quote != '\0') {
				if (C == Quote) {
					Quote = '\0';
					Has = true;
					continue;
				}
				if (C == '\\' && Quote == '"' && i + 1 < Command.Length) {
					Current.Append(Command[++i]);
					Has = true;
					continue;
				}
				Current.Append(C);
				Has = true;
				continue;
			}

			if (C is '"' or '\'') {
				Quote = C;
				Has = true;
				continue;
			}
			if (C == '\\' && i + 1 < Command.Length) {
				Current.Append(Command[++i]);
				Has = true;
				continue;
			}
			if (char.IsWhiteSpace(C)) {
				Flush();
				continue;
			}
			if (C is '|' or ';' or '>' or '<') {
				Flush();
				Tokens.Add(C.ToString());
				continue;
			}
			Current.Append(C);
			Has = true;
		}
		Flush();
		return Tokens;
	}
}
