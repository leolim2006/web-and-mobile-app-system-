using Microsoft.EntityFrameworkCore;
using SportFacilityHub.Data;
using SportFacilityHub.Models;

namespace SportFacilityHub.Services
{
    public interface IBookingService
    {
        Task<bool> HasConflictAsync(int facilityId, DateTime bookingDate, TimeSpan start, TimeSpan end, int? ignoreBookingId = null);
        Task<List<(TimeSpan Start, TimeSpan End)>> GetBookedRangesAsync(int facilityId, DateTime date, int? ignoreBookingId = null);
        Task<Booking> CreateBookingAsync(int facilityId, int userId, DateTime bookingDate, TimeSpan start, TimeSpan end, string purpose);
        Task<List<Booking>> ListBookingsAsync(string category = null, string status = null, string searchText = null);
        Task<List<Booking>> ListBookingsForUserAsync(int userId);
        Task<Booking> GetBookingAsync(int id);
        Task UpdateStatusAsync(int bookingId, string newStatus);
        Task RescheduleAsync(int bookingId, DateTime bookingDate, TimeSpan start, TimeSpan end);
        (bool Allowed, string Reason) CanReschedule(Booking booking);
        Task CancelAsync(int bookingId);
        Task<List<Booking>> UpcomingBookingsAsync(int daysAhead = 1);
    }

    /// <summary>
    /// Port of BookingManager from database.py. Shared engine for the Room,
    /// Sports, and Equipment booking modules (a/b/c in the brief),
    /// distinguished by the related Facility's Category.
    /// </summary>
    public class BookingService : IBookingService
    {
        private readonly ApplicationDbContext _db;
        private readonly IPaymentService _payments;

        // "before 3 hours cannot reschedule" - reschedule is only allowed
        // while the booking's original start time is still more than this
        // far away.
        private const int RescheduleCutoffHours = 3;

        public BookingService(ApplicationDbContext db, IPaymentService payments)
        {
            _db = db;
            _payments = payments;
        }

        private static void AssertMembershipActive(AppUser user)
        {
            if (user == null)
                throw new InvalidOperationException("Requester does not exist.");
            if (user.ExpiryDate.Date < DateTime.Today)
                throw new InvalidOperationException(
                    $"{user.Name}'s membership expired on {user.ExpiryDate:dd-MM-yyyy}. " +
                    "Please renew their membership before booking.");
        }

        public async Task<bool> HasConflictAsync(int facilityId, DateTime bookingDate, TimeSpan start, TimeSpan end, int? ignoreBookingId = null)
        {
            var existing = await _db.Bookings
                .Where(b => b.FacilityId == facilityId
                         && b.BookingDate.Date == bookingDate.Date
                         && (b.Status == "Pending" || b.Status == "Approved"))
                .ToListAsync();

            foreach (var b in existing)
            {
                if (ignoreBookingId.HasValue && b.Id == ignoreBookingId.Value) continue;
                // Overlap test: new_start < existing_end AND existing_start < new_end
                if (start < b.EndTime && b.StartTime < end)
                    return true;
            }
            return false;
        }

        // Feeds the web equivalent of TimeSlotTimeline.set_booked(): every
        // Pending/Approved range already taken for this facility+date, so
        // the picker can grey those slots out before the person even tries
        // to submit a clashing time.
        public async Task<List<(TimeSpan Start, TimeSpan End)>> GetBookedRangesAsync(int facilityId, DateTime date, int? ignoreBookingId = null)
        {
            var query = _db.Bookings
                .Where(b => b.FacilityId == facilityId
                         && b.BookingDate.Date == date.Date
                         && (b.Status == "Pending" || b.Status == "Approved"));
            if (ignoreBookingId.HasValue)
                query = query.Where(b => b.Id != ignoreBookingId.Value);

            var bookings = await query.OrderBy(b => b.StartTime).ToListAsync();
            return bookings.Select(b => (b.StartTime, b.EndTime)).ToList();
        }

        public async Task<Booking> CreateBookingAsync(int facilityId, int userId, DateTime bookingDate, TimeSpan start, TimeSpan end, string purpose)
        {
            purpose = (purpose ?? "").Trim();
            if (facilityId == 0 || userId == 0 || string.IsNullOrEmpty(purpose))
                throw new InvalidOperationException("Facility, requester, date, start time, end time, and purpose are required.");

            var user = await _db.Users.FindAsync(userId);
            AssertMembershipActive(user);

            // "Unpaid members can still browse but cannot book" - only
            // applies to the Member role; Staff/Admin don't pay a personal
            // monthly fee to use facilities.
            if (user.Role == "Member" && !await _payments.HasActiveMembershipAsync(userId))
                throw new InvalidOperationException(
                    $"Your monthly membership fee (RM{PaymentService.MonthlyFee:0.00}) hasn't been paid yet. " +
                    "Please pay on the Billing page before booking.");

            var facility = await _db.Facilities.FindAsync(facilityId)
                ?? throw new InvalidOperationException("Facility does not exist.");
            if (facility.Condition is "Under Maintenance" or "Out of Service")
                throw new InvalidOperationException($"'{facility.Name}' is currently {facility.Condition} and cannot be booked.");
            if (end <= start)
                throw new InvalidOperationException("End time must be after start time.");
            if (bookingDate.Date + start < DateTime.Now)
                throw new InvalidOperationException("That time has already passed - please pick an upcoming time slot.");
            if (await HasConflictAsync(facilityId, bookingDate, start, end))
                throw new InvalidOperationException("This facility is already booked for the selected time slot.");

            var booking = new Booking
            {
                FacilityId = facilityId,
                UserId = userId,
                BookingDate = bookingDate.Date,
                StartTime = start,
                EndTime = end,
                Purpose = purpose,
                Status = "Pending",
                CreatedAt = DateTime.Now
            };
            _db.Bookings.Add(booking);
            await _db.SaveChangesAsync();
            return booking;
        }

        public async Task<List<Booking>> ListBookingsAsync(string category = null, string status = null, string searchText = null)
        {
            var query = _db.Bookings.Include(b => b.Facility).Include(b => b.User).AsQueryable();
            if (!string.IsNullOrEmpty(category) && category != "All")
                query = query.Where(b => b.Facility.Category == category);
            if (!string.IsNullOrEmpty(status) && status != "All")
                query = query.Where(b => b.Status == status);
            if (!string.IsNullOrEmpty(searchText))
                query = query.Where(b => b.Facility.Name.Contains(searchText)
                                       || b.User.Name.Contains(searchText)
                                       || b.Purpose.Contains(searchText));
            return await query.OrderByDescending(b => b.BookingDate).ThenByDescending(b => b.StartTime).ToListAsync();
        }

        public Task<List<Booking>> ListBookingsForUserAsync(int userId) =>
            _db.Bookings.Include(b => b.Facility)
                .Where(b => b.UserId == userId)
                .OrderByDescending(b => b.BookingDate).ThenByDescending(b => b.StartTime)
                .ToListAsync();

        public Task<Booking> GetBookingAsync(int id) =>
            _db.Bookings.Include(b => b.Facility).Include(b => b.User)
                .FirstOrDefaultAsync(b => b.Id == id);

        public async Task UpdateStatusAsync(int bookingId, string newStatus)
        {
            var booking = await _db.Bookings.Include(b => b.User).FirstOrDefaultAsync(b => b.Id == bookingId)
                ?? throw new InvalidOperationException("Booking not found.");
            if (newStatus == "Approved")
                AssertMembershipActive(booking.User);
            booking.Status = newStatus;
            await _db.SaveChangesAsync();
        }

        public async Task RescheduleAsync(int bookingId, DateTime bookingDate, TimeSpan start, TimeSpan end)
        {
            var booking = await _db.Bookings.Include(b => b.User).FirstOrDefaultAsync(b => b.Id == bookingId)
                ?? throw new InvalidOperationException("Booking not found.");
            AssertMembershipActive(booking.User);

            var (allowed, reason) = CanReschedule(booking);
            if (!allowed)
                throw new InvalidOperationException(reason);

            if (bookingDate.Date + start < DateTime.Now)
                throw new InvalidOperationException("That time has already passed - please pick an upcoming time slot.");
            if (await HasConflictAsync(booking.FacilityId, bookingDate, start, end, ignoreBookingId: bookingId))
                throw new InvalidOperationException("New time slot conflicts with an existing booking.");
            booking.BookingDate = bookingDate.Date;
            booking.StartTime = start;
            booking.EndTime = end;
            await _db.SaveChangesAsync();
        }

        // "before 3 hours cannot reschedule, and if the time finished or the
        // booking is already complete/cancelled, also cannot reschedule."
        // Used both to gate RescheduleAsync itself and to decide whether the
        // Reschedule button/link should even be shown.
        public (bool Allowed, string Reason) CanReschedule(Booking booking)
        {
            if (booking.Status is "Cancelled" or "Completed")
                return (false, $"This booking is already {booking.Status.ToLower()} and can't be rescheduled.");

            var startsAt = booking.BookingDate.Date + booking.StartTime;
            if (DateTime.Now >= startsAt)
                return (false, "This booking's time has already passed and can't be rescheduled.");
            if (DateTime.Now >= startsAt.AddHours(-RescheduleCutoffHours))
                return (false, $"Bookings can only be rescheduled more than {RescheduleCutoffHours} hours before their start time.");

            return (true, null);
        }

        public Task CancelAsync(int bookingId) => UpdateStatusAsync(bookingId, "Cancelled");

        public Task<List<Booking>> UpcomingBookingsAsync(int daysAhead = 1)
        {
            var today = DateTime.Today;
            var limit = today.AddDays(daysAhead);
            return _db.Bookings.Include(b => b.Facility).Include(b => b.User)
                .Where(b => b.Status == "Approved" && b.BookingDate >= today && b.BookingDate <= limit)
                .OrderBy(b => b.BookingDate).ThenBy(b => b.StartTime)
                .ToListAsync();
        }
    }
}
