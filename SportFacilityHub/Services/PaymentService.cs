using Microsoft.EntityFrameworkCore;
using SportFacilityHub.Data;
using SportFacilityHub.Models;

namespace SportFacilityHub.Services
{
    public class PaymentResult
    {
        public bool Success { get; set; }
        public string Error { get; set; }
        public Payment Payment { get; set; }
    }

    public interface IPaymentService
    {
        Task<bool> HasActiveMembershipAsync(int userId);
        Task<Payment> GetLatestPaymentAsync(int userId);
        Task<Payment> GetByIdAsync(int paymentId);
        Task<List<Payment>> GetHistoryAsync(int userId);
        Task<PaymentResult> PayByCardAsync(int userId, string cardNumber, string expiryMonthYear, string cvv, string cardholderName);
        Task<Payment> CreatePendingQrPaymentAsync(int userId);
        Task<Payment> GetByTransactionRefAsync(string transactionRef);
        Task<PaymentResult> ConfirmQrPaymentAsync(string transactionRef, string phoneNumber);
        bool IsQrExpired(Payment payment);
    }

    /// <summary>
    /// Monthly membership billing (RM120/month). A member can browse
    /// facilities regardless of payment status, but BookingService blocks
    /// actually creating a booking unless HasActiveMembershipAsync is true -
    /// see BookingService.CreateBookingAsync.
    ///
    /// Neither payment path talks to a real bank or e-wallet network - see
    /// CardValidator and the QR/tunnel README section for why "actually"
    /// processing a Visa charge or a TNG transfer needs a registered
    /// payment gateway, not just correct-looking code. What IS real here:
    /// the QR-scan-to-confirm user flow, which works end-to-end exactly
    /// like the PHP + cloudflared tunnel version this was ported from.
    /// </summary>
    public class PaymentService : IPaymentService
    {
        public const decimal MonthlyFee = 120.00m;
        public const int QrExpiryMinutes = 5;
        private readonly ApplicationDbContext _db;

        public PaymentService(ApplicationDbContext db) => _db = db;

        public bool IsQrExpired(Payment payment) =>
            payment.Method == "QR" && payment.Status == "Pending"
            && DateTime.Now > payment.CreatedAt.AddMinutes(QrExpiryMinutes);

        public async Task<bool> HasActiveMembershipAsync(int userId)
        {
            var latest = await _db.Payments
                .Where(p => p.UserId == userId && p.Status == "Paid")
                .OrderByDescending(p => p.PeriodEnd)
                .FirstOrDefaultAsync();
            return latest != null && latest.PeriodEnd.Date >= DateTime.Today;
        }

        public Task<Payment> GetLatestPaymentAsync(int userId) =>
            _db.Payments.Where(p => p.UserId == userId)
                .OrderByDescending(p => p.CreatedAt)
                .FirstOrDefaultAsync();

        public Task<Payment> GetByIdAsync(int paymentId) =>
            _db.Payments.Include(p => p.User).FirstOrDefaultAsync(p => p.Id == paymentId);

        public Task<List<Payment>> GetHistoryAsync(int userId) =>
            _db.Payments.Include(p => p.User).Where(p => p.UserId == userId)
                .OrderByDescending(p => p.CreatedAt)
                .ToListAsync();

        public async Task<PaymentResult> PayByCardAsync(int userId, string cardNumber, string expiryMonthYear, string cvv, string cardholderName)
        {
            if (string.IsNullOrWhiteSpace(cardholderName))
                return new PaymentResult { Success = false, Error = "Cardholder name is required." };

            var validation = CardValidator.Validate(cardNumber, expiryMonthYear, cvv);
            if (!validation.IsValid)
                return new PaymentResult { Success = false, Error = validation.Error };

            var digits = new string((cardNumber ?? "").Where(char.IsDigit).ToArray());
            var (start, end) = CurrentBillingPeriod();

            var payment = new Payment
            {
                UserId = userId,
                Amount = MonthlyFee,
                Method = "Card",
                Status = "Paid",
                PeriodStart = start,
                PeriodEnd = end,
                CardLast4 = digits[^4..],
                CardBrand = validation.Brand,
                PaidAt = DateTime.Now
            };
            _db.Payments.Add(payment);
            await _db.SaveChangesAsync();
            return new PaymentResult { Success = true, Payment = payment };
        }

        public async Task<Payment> CreatePendingQrPaymentAsync(int userId)
        {
            var (start, end) = CurrentBillingPeriod();
            var payment = new Payment
            {
                UserId = userId,
                Amount = MonthlyFee,
                Method = "QR",
                Status = "Pending",
                PeriodStart = start,
                PeriodEnd = end,
                TransactionRef = Guid.NewGuid().ToString("N")
            };
            _db.Payments.Add(payment);
            await _db.SaveChangesAsync();
            return payment;
        }

        public Task<Payment> GetByTransactionRefAsync(string transactionRef) =>
            _db.Payments.Include(p => p.User).FirstOrDefaultAsync(p => p.TransactionRef == transactionRef);

        public async Task<PaymentResult> ConfirmQrPaymentAsync(string transactionRef, string phoneNumber)
        {
            var payment = await _db.Payments.Include(p => p.User).FirstOrDefaultAsync(p => p.TransactionRef == transactionRef);
            if (payment == null)
                return new PaymentResult { Success = false, Error = "Payment not found - the QR code may have expired." };
            if (payment.Status == "Paid")
                return new PaymentResult { Success = true, Payment = payment }; // already confirmed, e.g. double-tap
            if (IsQrExpired(payment))
            {
                payment.Status = "Failed";
                await _db.SaveChangesAsync();
                return new PaymentResult { Success = false, Error = $"This QR code expired after {QrExpiryMinutes} minutes of inactivity. Please generate a new one.", Payment = payment };
            }
            if (string.IsNullOrWhiteSpace(phoneNumber))
                return new PaymentResult { Success = false, Error = "Enter the phone number to pay with.", Payment = payment };

            payment.Status = "Paid";
            payment.PhoneNumber = phoneNumber.Trim();
            payment.PaidAt = DateTime.Now;
            await _db.SaveChangesAsync();
            return new PaymentResult { Success = true, Payment = payment };
        }

        private static (DateTime start, DateTime end) CurrentBillingPeriod()
        {
            var start = DateTime.Today;
            return (start, start.AddMonths(1).AddDays(-1));
        }
    }
}
