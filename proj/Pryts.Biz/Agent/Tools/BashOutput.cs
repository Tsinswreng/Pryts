namespace Pryts.Biz.Agent.Tools;

using Tsinswreng.CsCore;

[Doc("""
bash 子進程輸出的共用解碼與讀取。

*為何要共用*：前台 `BashTool` 與背景 `SvcJobs` 都會啟動 bash；若各自設定
`StandardOutputEncoding`，很容易只修好其中一條。這裡直接讀原始位元組，
嚴格按 UTF-8 解；失敗才退 GBK（936），並去掉開頭 BOM。

*為何不用 `OutputDataReceived`*：那個事件拿到的已經是解碼後的字串，
無法在非法 UTF-8 時回頭用 GBK 重解。這裡自己按行切位元組。
""")]
public static partial class BashOutput {
	[Doc("單行最多保留的位元組數；超過就丟棄其餘部分並在行尾標記。")]
	public const i32 MaxLineBytes = 64 * 1024;

	[Doc("嚴格 UTF-8 解碼器；遇到非法位元組會拋，讓我們有機會改用 GBK。")]
	static readonly System.Text.UTF8Encoding StrictUtf8 = new(false, true);

	[Doc("GBK 解碼器的惰性初始化；.NET Core 需先註冊 CodePages 提供者。")]
	static readonly Lazy<bool> CodePagesReady = new(() => {
		System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);
		return true;
	});

	[Doc("把一段原始位元組解成文字；先嚴格 UTF-8，失敗退 GBK，最後去掉 BOM。")]
	public static partial str Decode(ReadOnlySpan<byte> Bytes);

	[Doc("逐行讀取一個 stream，解碼後回呼；回呼在讀取執行緒上呼叫。")]
	public static partial Task PumpAsync(Stream Stream, Action<str> OnLine, CT Ct);
}
