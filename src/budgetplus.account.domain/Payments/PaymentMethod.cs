namespace Budgetplus.Accounts.Domain.Payments;

/// <summary>Meios de pagamento suportados para lancamentos de gastos.</summary>
public enum PaymentMethod
{
    Cash = 0,         // dinheiro
    Pix = 1,
    Boleto = 2,
    CreditCard = 3,   // cartao de credito
    DebitCard = 4,    // cartao de debito
    BankTransfer = 5  // transferencia (TED/DOC)
}

/// <param name="RequiresCard">
/// O lancamento precisa de um cartao de credito cadastrado (<c>creditCardId</c>), porque entra numa fatura. So o
/// <see cref="PaymentMethod.CreditCard"/>: o debito sai direto da conta, sem fatura. E a mesma regra do servico
/// transactions, que recusa <c>creditCardId</c> em qualquer outro meio (<c>transaction.card_not_allowed</c>); os
/// fronts mostram o campo do cartao por este valor.
/// </param>
public sealed record PaymentMethodInfo(PaymentMethod Method, string DisplayName, bool RequiresCard)
{
    /// <summary>
    /// Identificador canonico do meio de pagamento: o nome do enum (ex.: "CreditCard").
    /// E o mesmo valor que o servico transactions aceita e devolve, e sobre o qual o
    /// reporting agrupa — contrato unico de ponta a ponta.
    /// </summary>
    public string Code => Method.ToString();
}

/// <summary>Catalogo estavel dos meios de pagamento, exposto pela API.</summary>
public static class PaymentMethodCatalog
{
    public static readonly IReadOnlyList<PaymentMethodInfo> All =
    [
        new(PaymentMethod.Cash, "Dinheiro", RequiresCard: false),
        new(PaymentMethod.Pix, "Pix", RequiresCard: false),
        new(PaymentMethod.Boleto, "Boleto", RequiresCard: false),
        new(PaymentMethod.CreditCard, "Cartao de credito", RequiresCard: true),
        new(PaymentMethod.DebitCard, "Cartao de debito", RequiresCard: false),
        new(PaymentMethod.BankTransfer, "Transferencia bancaria", RequiresCard: false)
    ];
}
