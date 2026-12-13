namespace Pryts.Core.Infra;

public interface IMk<T>
	where T : class
{
	static abstract T Mk();
}
