using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace QMarket.Api.Models;

[Table("Expenses")]
public class Expense
{
    public long Id { get; set; }
    [MaxLength(200)] public string Title { get; set; } = "";
    public decimal Amount { get; set; }
    public DateTime ExpenseDate { get; set; }
    [MaxLength(500)] public string? Notes { get; set; }
    public int? CreatedByUserId { get; set; }
    public User? CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; }
}

[Table("Payments")]
public class Payment
{
    public long Id { get; set; }
    [MaxLength(10)] public string PartyType { get; set; } = "Customer";
    public int PartyId { get; set; }
    public decimal Amount { get; set; }
    [MaxLength(20)] public string PaymentMethod { get; set; } = "Cash";
    public DateTime PaymentDate { get; set; }
    [MaxLength(300)] public string? Notes { get; set; }
    public int? CreatedByUserId { get; set; }
    public User? CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; }
}

[Table("Debts")]
public class Debt
{
    public long Id { get; set; }
    [MaxLength(10)] public string PartyType { get; set; } = "Customer";
    public int PartyId { get; set; }
    [MaxLength(20)] public string ReferenceType { get; set; } = "";
    public long ReferenceId { get; set; }
    public decimal DebitAmount { get; set; }
    public decimal CreditAmount { get; set; }
    public DateTime CreatedAt { get; set; }
}

[Table("CollectionAccounts")]
public class CollectionAccount
{
    public int Id { get; set; }
    [MaxLength(20)] public string Kind { get; set; } = "Wallet"; // Wallet / Bank
    [MaxLength(100)] public string Name { get; set; } = "";       // مثل: محفظة جيب، بنك الكريمي
    [MaxLength(100)] public string AccountNumber { get; set; } = "";
    [MaxLength(100)] public string? AccountName { get; set; }     // اسم صاحب الحساب/المحفظة
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }
}
