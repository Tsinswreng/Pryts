namespace Pryts.Core.Agent;

using Tsinswreng.CsCore;

[Doc("權限模式。只有兩檔, 不做逐次審批。")]
public enum EPermMode{
	[Doc("只讀: 只放行讀取類工具, 禁止一切寫入與命令。")]
	ReadOnly,
	[Doc("完全權限: 放行全部工具。")]
	Full,
}
