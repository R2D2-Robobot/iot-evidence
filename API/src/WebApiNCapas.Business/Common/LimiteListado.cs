using WebApiNCapas.Business.Configuration;

namespace WebApiNCapas.Business.Common;

/// <summary>
/// Valida el límite de registros pedido en un listado.
/// null = valor por defecto; menor o igual a 0, o mayor al máximo configurado = error de validación.
/// </summary>
public static class LimiteListado
{
    public static Resultado<int> Resolver(int? limite, ReglasNegocioOptions reglas)
    {
        if (limite is null)
        {
            return Resultado<int>.Ok(reglas.LimiteListadoPorDefecto);
        }

        if (limite <= 0 || limite > reglas.LimiteListadoMaximo)
        {
            return Resultado<int>.Fallo(TipoError.Validacion,
                $"El límite debe estar entre 1 y {reglas.LimiteListadoMaximo}.");
        }

        return Resultado<int>.Ok(limite.Value);
    }
}
