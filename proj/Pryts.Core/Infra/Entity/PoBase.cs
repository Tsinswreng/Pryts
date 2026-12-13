namespace Pryts.Core.Infra.Entity;
using Tsinswreng.CsSql;
using Pryts.Core.Infra.Json;
using Tsinswreng.CsEntity.CsSql;
using Tsinswreng.CsEntity;

public interface IAppPoBase : IBasePoBase,IAppSerializable {

}

public class AppPoBase:BasePoBase,IAppPoBase{
	
}


public static class PoBaseTblCfg {
	public static ITblSetter<T> CfgAppPoBase<T>(ITblSetter<T> Setter)
		where T : IBasePoBase, new()
	{
		return TblCfg.CfgPoBase(Setter);
	}
}
