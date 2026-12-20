using Budgetplus.Accounts.Domain.Payments;

namespace Budgetplus.Accounts.UnitTests;

/// <summary>
/// Catalogo de meios de pagamento: contrato com o transactions (que so aceita creditCardId no cartao de credito) e com
/// os fronts (que mostram o campo do cartao pelo RequiresCard).
/// </summary>
public sealed class PaymentMethodCatalogTests
{
    [Fact]
    public void Catalog_HasEveryMethodOnce_WithTheEnumNameAsCode()
    {
        var methods = PaymentMethodCatalog.All.Select(m => m.Method).Order().ToArray();

        Assert.Equal(Enum.GetValues<PaymentMethod>().Order().ToArray(), methods);
        Assert.All(PaymentMethodCatalog.All, m => Assert.Equal(m.Method.ToString(), m.Code));
    }

    [Fact]
    public void OnlyTheCreditCard_RequiresACard()
    {
        var requiringCard = PaymentMethodCatalog.All.Where(m => m.RequiresCard).Select(m => m.Method);

        Assert.Equal([PaymentMethod.CreditCard], requiringCard);
    }

    [Fact]
    public void DebitCard_DoesNotRequireACard()
    {
        // O debito sai direto da conta, sem fatura: pedir um cartao de credito fazia o transactions recusar o lancamento
        // (transaction.card_not_allowed) e a recorrencia, e tirava o debito da importacao de extrato.
        var debit = Assert.Single(PaymentMethodCatalog.All, m => m.Method == PaymentMethod.DebitCard);

        Assert.False(debit.RequiresCard);
    }
}
