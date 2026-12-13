//Impl: 聲明見 McpStdioTransport.cs。
namespace Pryts.Biz.Agent.Mcp;

using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using Pryts.Core;

public partial class McpStdioTransport{
	public partial McpStdioTransport(McpServerCfg Cfg, OptMcp Opt){
		this.Cfg = Cfg;
		this.Opt = Opt;
	}

	public partial Task StartAsync(CT Ct){
		// 1: 進程設定。參數逐項傳遞, 不經過 shell, 故參數裡的空白與引號都原樣。
		var Psi = new ProcessStartInfo{
			FileName = Cfg.Command,
			UseShellExecute = false,
			RedirectStandardInput = true,
			RedirectStandardOutput = true,
			RedirectStandardError = true,
			CreateNoWindow = true,
			StandardInputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
			StandardOutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
			StandardErrorEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
		};
		foreach(var Arg in Cfg.Args){
			Psi.ArgumentList.Add(Arg);
		}
		if(!str.IsNullOrWhiteSpace(Cfg.Cwd)){
			Psi.WorkingDirectory = Cfg.Cwd!;
		}
		foreach(var Kv in Cfg.Env){
			Psi.Environment[Kv.Key] = Kv.Value;
		}

		var Child = new Process{ StartInfo = Psi };
		// 先掛事件再啟動: 短命的伺服器可能在掛上之前就吐出錯誤訊息。
		Child.ErrorDataReceived += (_, E) => OnStderr(E.Data);

		try{
			if(!Child.Start()){
				Child.Dispose();
				throw new McpErr($"MCP server `{Cfg.Name}` did not start (`{Cfg.Command}`).");
			}
		} catch(Exception Ex) when (
			Ex is Win32Exception or InvalidOperationException or IOException or UnauthorizedAccessException
		){
			Child.Dispose();
			throw new McpErr(
				$"Failed to start MCP server `{Cfg.Name}` (`{Cfg.Command}`): {Ex.Message}", Ex
			);
		}

		// 2: 協定用 LF 分行; 自動 flush 讓每一行立刻到子進程。
		Child.StandardInput.NewLine = "\n";
		Child.StandardInput.AutoFlush = true;
		Child.BeginErrorReadLine();
		Proc = Child;
		return Task.CompletedTask;
	}

	public partial async Task<str?> ReadLineAsync(CT Ct){
		var P = Proc ?? throw new McpErr($"MCP server `{Cfg.Name}` is not running.");
		try{
			return await P.StandardOutput.ReadLineAsync(Ct).ConfigureAwait(false);
		} catch(OperationCanceledException){
			throw;
		} catch(Exception Ex) when (Ex is IOException or InvalidOperationException){
			// 管道被關掉時當作串流結束; 由上層回報「連線已關閉」。
			return null;
		}
	}

	public partial async Task WriteLineAsync(str Line, CT Ct){
		var P = Proc ?? throw new McpErr($"MCP server `{Cfg.Name}` is not running.");
		try{
			await P.StandardInput.WriteLineAsync(Line.AsMemory(), Ct).ConfigureAwait(false);
		} catch(OperationCanceledException){
			throw;
		} catch(Exception Ex) when (Ex is IOException or InvalidOperationException){
			throw new McpErr($"Failed to write to MCP server `{Cfg.Name}`: {Ex.Message}", Ex);
		}
	}

	public partial async ValueTask DisposeAsync(){
		var P = Proc;
		Proc = null;
		if(P is null){
			return;
		}

		// 1: 先關 stdin: 正常的伺服器看到 EOF 會自己退出。
		try{
			P.StandardInput.Close();
		} catch(Exception Ex) when (Ex is IOException or InvalidOperationException){
			// 已經關掉或子進程已死, 不影響後續回收。
		}

		// 2: 等一小段; 沒退出就殺整棵樹, 否則孫進程會殘留。
		try{
			if(!P.HasExited){
				await P.WaitForExitAsync().WaitAsync(Opt.ShutdownTimeout).ConfigureAwait(false);
			}
		} catch(Exception Ex) when (Ex is TimeoutException or InvalidOperationException){
			try{
				P.Kill(entireProcessTree: true);
				await P.WaitForExitAsync().WaitAsync(Opt.ShutdownTimeout).ConfigureAwait(false);
			} catch(Exception KillEx) when (
				KillEx is InvalidOperationException
					or TimeoutException
					or Win32Exception
					or NotSupportedException
			){
				// 殺不掉(權限不足、平臺不支援整棵樹、進程已結束)時只留警告:
				// 回收失敗不該打斷宿主收尾, 更不能讓 DisposeAsync 拋出。
				AppLog.Warn($"Failed to kill MCP server `{Cfg.Name}` (pid {P.Id}): {KillEx.Message}");
			}
		} finally{
			P.Dispose();
		}
	}

	private partial void OnStderr(str? Line){
		if(Line is null){
			return;
		}
		lock(StderrLines){
			StderrLines.Add(Line);
			// 只留最後幾行: 長時間執行的伺服器可能刷大量日誌。
			while(StderrLines.Count > Opt.StderrTailLines){
				StderrLines.RemoveAt(0);
			}
		}
	}
}
