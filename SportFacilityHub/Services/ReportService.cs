using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using SkiaSharp;
using SportFacilityHub.Data;
using SportFacilityHub.Models;

namespace SportFacilityHub.Services
{
    public class FacilityPopularity { public string Name { get; set; } public string Category { get; set; } public int BookingCount { get; set; } }
    public class HotUser { public string Name { get; set; } public string MemberId { get; set; } public int BookingCount { get; set; } }
    public class ActivityItem { public string Type { get; set; } public string Description { get; set; } public DateTime When { get; set; } }
    public class CategorySlice { public string Category { get; set; } public int Count { get; set; } }

    public class ReportSummary
    {
        public int TotalFacilities { get; set; }
        public int TotalMembers { get; set; }
        public int TotalBookings { get; set; }
        public int BookingsThisMonth { get; set; }
        public decimal RevenueThisMonth { get; set; }
        public int FeedbackCount { get; set; }
    }

    public class ReportData
    {
        public DateTime GeneratedAt { get; set; }
        public ReportSummary Summary { get; set; }
        public List<FacilityPopularity> FacilityPopularity { get; set; }
        public List<HotUser> HotUsers { get; set; }
        public List<Payment> RecentPayments { get; set; }
        public List<ActivityItem> RecentChanges { get; set; }
        public List<CategorySlice> CategoryDistribution { get; set; }
        public List<Feedback> RecentFeedback { get; set; }
    }

    public interface IReportService
    {
        Task<ReportData> GetReportDataAsync();
        byte[] GeneratePdf(ReportData data, string preparedBy = null);
        byte[] DrawCategoryPieChart(List<CategorySlice> slices, int size = 480);
    }

    /// <summary>
    /// Powers the admin Report page: facility popularity, a recent-activity
    /// feed, recent payments, a category-distribution pie chart, "hot"
    /// (most active) members, and recent feedback - plus turning all of
    /// that into a formatted PDF suitable for handing to management, not
    /// just a printout of the web page.
    ///
    /// The pie chart is drawn with SkiaSharp (already a project dependency
    /// for QR/barcode generation) rather than pulling in a separate
    /// charting library - one image is shared by both the on-screen page
    /// and the PDF, so they can never show different-looking charts.
    /// </summary>
    public class ReportService : IReportService
    {
        private static readonly SKColor[] PieColors =
        {
            new(0x5B, 0x5F, 0xEF), new(0x0F, 0x94, 0x78), new(0xEB, 0x7C, 0x20),
            new(0x25, 0x63, 0xEB), new(0xC9, 0x97, 0x0D), new(0xC0, 0x39, 0x2B)
        };
        private static readonly string BrandColor = Colors.Blue.Darken2; // close to the app's #5b5fef

        private readonly ApplicationDbContext _db;
        private readonly IWebHostEnvironment _env;
        private readonly IStringLocalizer<SportFacilityHub.SharedResource> _t;

        public ReportService(ApplicationDbContext db, IWebHostEnvironment env, IStringLocalizer<SportFacilityHub.SharedResource> localizer)
        {
            _db = db;
            _env = env;
            _t = localizer;
        }

        public async Task<ReportData> GetReportDataAsync()
        {
            var facilityPopularity = await _db.Bookings
                .GroupBy(b => new { b.FacilityId, b.Facility.Name, b.Facility.Category })
                .Select(g => new FacilityPopularity { Name = g.Key.Name, Category = g.Key.Category, BookingCount = g.Count() })
                .OrderByDescending(f => f.BookingCount)
                .ToListAsync();

            var hotUsers = await _db.Bookings
                .Where(b => b.User.Role == "Member")
                .GroupBy(b => new { b.UserId, b.User.Name, b.User.MemberId })
                .Select(g => new HotUser { Name = g.Key.Name, MemberId = g.Key.MemberId, BookingCount = g.Count() })
                .OrderByDescending(u => u.BookingCount)
                .Take(5)
                .ToListAsync();

            var recentPayments = await _db.Payments
                .Include(p => p.User)
                .Where(p => p.Status == "Paid")
                .OrderByDescending(p => p.CreatedAt)
                .Take(8)
                .ToListAsync();

            var recentBookings = await _db.Bookings
                .Include(b => b.Facility).Include(b => b.User)
                .OrderByDescending(b => b.CreatedAt)
                .Take(8)
                .Select(b => new ActivityItem
                {
                    Type = "Booking",
                    Description = $"{b.User.Name} booked {b.Facility.Name} for {b.BookingDate:dd MMM yyyy}",
                    When = b.CreatedAt
                })
                .ToListAsync();

            var recentMaintenance = await _db.MaintenanceLogs
                .Include(m => m.Facility)
                .OrderByDescending(m => m.LogDate)
                .Take(8)
                .Select(m => new ActivityItem
                {
                    Type = "Maintenance",
                    Description = $"{m.Facility.Name}: {m.Description} ({m.Status})",
                    When = m.LogDate
                })
                .ToListAsync();

            var recentChanges = recentBookings.Concat(recentMaintenance)
                .OrderByDescending(a => a.When)
                .Take(10)
                .ToList();

            var categoryDistribution = await _db.Bookings
                .GroupBy(b => b.Facility.Category)
                .Select(g => new CategorySlice { Category = g.Key, Count = g.Count() })
                .ToListAsync();

            var recentFeedback = await _db.Feedbacks
                .Include(f => f.SubmittedByUser)
                .Include(f => f.Images)
                .OrderByDescending(f => f.CreatedAt)
                .Take(10)
                .ToListAsync();

            var monthStart = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
            var summary = new ReportSummary
            {
                TotalFacilities = await _db.Facilities.CountAsync(),
                TotalMembers = await _db.Users.CountAsync(u => u.Role == "Member"),
                TotalBookings = await _db.Bookings.CountAsync(),
                BookingsThisMonth = await _db.Bookings.CountAsync(b => b.CreatedAt >= monthStart),
                RevenueThisMonth = await _db.Payments.Where(p => p.Status == "Paid" && p.PaidAt >= monthStart).SumAsync(p => (decimal?)p.Amount) ?? 0,
                FeedbackCount = await _db.Feedbacks.CountAsync()
            };

            return new ReportData
            {
                GeneratedAt = DateTime.Now,
                Summary = summary,
                FacilityPopularity = facilityPopularity,
                HotUsers = hotUsers,
                RecentPayments = recentPayments,
                RecentChanges = recentChanges,
                CategoryDistribution = categoryDistribution,
                RecentFeedback = recentFeedback
            };
        }

        // ---- pie chart (shared by the web page and the PDF) --------------------------
        public byte[] DrawCategoryPieChart(List<CategorySlice> slices, int size = 480)
        {
            var total = slices.Sum(s => s.Count);
            using var bitmap = new SKBitmap(size, size);
            using var canvas = new SKCanvas(bitmap);
            canvas.Clear(SKColors.Transparent);

            if (total == 0)
            {
                using var emptyPaint = new SKPaint { Color = SKColors.LightGray, IsAntialias = true };
                canvas.DrawCircle(size / 2f, size / 2f, size / 2f - 10, emptyPaint);
                using var img = SKImage.FromBitmap(bitmap);
                using var data = img.Encode(SKEncodedImageFormat.Png, 100);
                return data.ToArray();
            }

            var rect = new SKRect(10, 10, size - 10, size - 10);
            float startAngle = -90;
            for (var i = 0; i < slices.Count; i++)
            {
                var sweep = 360f * slices[i].Count / total;
                using var paint = new SKPaint { Color = PieColors[i % PieColors.Length], IsAntialias = true, Style = SKPaintStyle.Fill };
                using var path = new SKPath();
                path.MoveTo(size / 2f, size / 2f);
                path.ArcTo(rect, startAngle, sweep, false);
                path.Close();
                canvas.DrawPath(path, paint);
                startAngle += sweep;
            }

            using var image = SKImage.FromBitmap(bitmap);
            using var encoded = image.Encode(SKEncodedImageFormat.Png, 100);
            return encoded.ToArray();
        }

        // ---- PDF: a formatted report, not a printout of the web page ------------------------
        // Uses the SAME IStringLocalizer as the web page, so the PDF (and
        // the emailed copy of it) comes out in whatever language the admin
        // had selected at the moment they clicked Generate/Email - no
        // separate "PDF language" setting needed.
        public byte[] GeneratePdf(ReportData data, string preparedBy = null)
        {
            var pieChartBytes = DrawCategoryPieChart(data.CategoryDistribution);
            byte[] logoBytes = null;
            var logoPath = Path.Combine(_env.WebRootPath, "images", "logo.png");
            if (File.Exists(logoPath)) logoBytes = File.ReadAllBytes(logoPath);

            var document = Document.Create(container =>
            {
                // ---- Cover page --------------------------------------------------------------
                container.Page(page =>
                {
                    page.Size(PageSizes.A4);
                    page.Margin(40);
                    page.DefaultTextStyle(x => x.FontSize(11));
                    page.Content().Column(col =>
                    {
                        if (logoBytes != null)
                        {
                            col.Item().PaddingTop(120).AlignCenter().Height(70).Image(logoBytes).FitHeight();
                            col.Item().PaddingTop(20).AlignCenter().Text("Sport Facility Hub").FontSize(26).Bold().FontColor(BrandColor);
                        }
                        else
                        {
                            col.Item().PaddingTop(140).AlignCenter().Text("Sport Facility Hub").FontSize(26).Bold().FontColor(BrandColor);
                        }
                        col.Item().AlignCenter().Text(_t["Administrative Report"].Value).FontSize(16).FontColor(Colors.Grey.Darken1);
                        col.Item().PaddingTop(40).AlignCenter().Text($"{_t["Generated:"].Value} {data.GeneratedAt:dd MMMM yyyy, h:mm tt}").FontSize(10).FontColor(Colors.Grey.Medium);
                        if (!string.IsNullOrEmpty(preparedBy))
                            col.Item().AlignCenter().Text($"{_t["Prepared by:"].Value} {preparedBy}").FontSize(10).FontColor(Colors.Grey.Medium);
                        col.Item().PaddingTop(4).AlignCenter().Text(_t["CONFIDENTIAL - For internal management review"].Value).FontSize(9).Italic().FontColor(Colors.Grey.Medium);
                    });
                    page.Footer().AlignCenter().Text(_t["Sport Facility Hub Administrative Report"].Value).FontSize(8).FontColor(Colors.Grey.Medium);
                });

                // ---- Content pages --------------------------------------------------------------
                container.Page(page =>
                {
                    page.Size(PageSizes.A4);
                    page.Margin(35);
                    page.DefaultTextStyle(x => x.FontSize(9.5f));

                    page.Header().Column(col =>
                    {
                        col.Item().Row(row =>
                        {
                            row.RelativeItem().Text("Sport Facility Hub").FontSize(11).Bold().FontColor(BrandColor);
                            row.ConstantItem(150).AlignRight().Text(data.GeneratedAt.ToString("dd MMM yyyy")).FontSize(9).FontColor(Colors.Grey.Medium);
                        });
                        col.Item().PaddingTop(3).Height(1.5f).Background(BrandColor);
                    });

                    page.Content().PaddingTop(15).Column(col =>
                    {
                        col.Spacing(16);

                        // ---- Executive summary --------------------------------------------------
                        col.Item().Column(section =>
                        {
                            SectionHeading(section, _t["Executive Summary"].Value);
                            section.Item().Row(row =>
                            {
                                SummaryCard(row, _t["Total Facilities"].Value, data.Summary.TotalFacilities.ToString());
                                SummaryCard(row, _t["Total Members"].Value, data.Summary.TotalMembers.ToString());
                                SummaryCard(row, _t["Total Bookings"].Value, data.Summary.TotalBookings.ToString());
                            });
                            section.Item().PaddingTop(6).Row(row =>
                            {
                                SummaryCard(row, _t["Bookings This Month"].Value, data.Summary.BookingsThisMonth.ToString());
                                SummaryCard(row, _t["Revenue This Month"].Value, $"RM{data.Summary.RevenueThisMonth:0.00}");
                                SummaryCard(row, _t["Feedback Received"].Value, data.Summary.FeedbackCount.ToString());
                            });
                        });

                        // ---- Facility popularity --------------------------------------------------
                        col.Item().Column(section =>
                        {
                            SectionHeading(section, _t["Facility Popularity"].Value);
                            section.Item().Table(table =>
                            {
                                table.ColumnsDefinition(c => { c.RelativeColumn(3); c.RelativeColumn(2); c.RelativeColumn(2); });
                                TableHeaderRow(table, _t["Facilities"].Value, _t["Category"].Value, _t["Bookings"].Value);
                                var alt = false;
                                foreach (var f in data.FacilityPopularity)
                                {
                                    var bg = alt ? Colors.Grey.Lighten4 : Colors.White; alt = !alt;
                                    table.Cell().Background(bg).Padding(4).Text(f.Name);
                                    table.Cell().Background(bg).Padding(4).Text(_t[f.Category].Value);
                                    table.Cell().Background(bg).Padding(4).Text(f.BookingCount.ToString());
                                }
                            });
                        });

                        // ---- Pie chart + hot members --------------------------------------------------
                        col.Item().Row(row =>
                        {
                            row.RelativeItem().Column(section =>
                            {
                                SectionHeading(section, _t["Bookings by Category"].Value);
                                section.Item().Image(pieChartBytes).FitWidth();
                                foreach (var s in data.CategoryDistribution)
                                    section.Item().Text($"\u25cf {_t[s.Category].Value}: {s.Count}").FontSize(8.5f);
                            });
                            row.ConstantItem(20);
                            row.RelativeItem().Column(section =>
                            {
                                SectionHeading(section, _t["Hot Members"].Value);
                                section.Item().Text(_t["Most bookings made"].Value).FontSize(8).Italic().FontColor(Colors.Grey.Medium);
                                section.Item().Table(table =>
                                {
                                    table.ColumnsDefinition(c => { c.RelativeColumn(3); c.RelativeColumn(1); });
                                    TableHeaderRow(table, _t["Member"].Value, _t["Bookings"].Value);
                                    var alt = false;
                                    foreach (var u in data.HotUsers)
                                    {
                                        var bg = alt ? Colors.Grey.Lighten4 : Colors.White; alt = !alt;
                                        table.Cell().Background(bg).Padding(4).Text($"{u.Name} ({u.MemberId})");
                                        table.Cell().Background(bg).Padding(4).Text(u.BookingCount.ToString());
                                    }
                                });
                            });
                        });

                        // ---- Recent payments --------------------------------------------------
                        col.Item().Column(section =>
                        {
                            SectionHeading(section, _t["Recent Payments"].Value);
                            section.Item().Table(table =>
                            {
                                table.ColumnsDefinition(c => { c.RelativeColumn(2); c.RelativeColumn(3); c.RelativeColumn(2); c.RelativeColumn(2); });
                                TableHeaderRow(table, _t["Date"].Value, _t["Member"].Value, _t["Method"].Value, _t["Amount"].Value);
                                var alt = false;
                                foreach (var p in data.RecentPayments)
                                {
                                    var bg = alt ? Colors.Grey.Lighten4 : Colors.White; alt = !alt;
                                    table.Cell().Background(bg).Padding(4).Text(p.CreatedAt.ToString("dd MMM yyyy"));
                                    table.Cell().Background(bg).Padding(4).Text(p.User?.Name ?? "-");
                                    table.Cell().Background(bg).Padding(4).Text(_t[p.Method].Value);
                                    table.Cell().Background(bg).Padding(4).Text($"RM{p.Amount:0.00}");
                                }
                            });
                        });

                        // ---- Recent changes --------------------------------------------------
                        col.Item().Column(section =>
                        {
                            SectionHeading(section, _t["Recent Changes"].Value);
                            foreach (var a in data.RecentChanges)
                            {
                                section.Item().Row(row =>
                                {
                                    row.ConstantItem(85).Text(a.When.ToString("dd MMM, HH:mm")).FontSize(8).FontColor(Colors.Grey.Medium);
                                    row.ConstantItem(70).Text(_t[a.Type].Value).FontSize(8).Bold();
                                    row.RelativeItem().Text(a.Description).FontSize(8.5f);
                                });
                            }
                        });

                        // ---- Recent feedback --------------------------------------------------
                        col.Item().Column(section =>
                        {
                            SectionHeading(section, _t["Recent Feedback"].Value);
                            if (!data.RecentFeedback.Any())
                                section.Item().Text(_t["No feedback submitted yet."].Value).FontColor(Colors.Grey.Medium);
                            foreach (var f in data.RecentFeedback)
                            {
                                section.Item().PaddingTop(4).Text($"\"{f.Title}\"").Bold().FontSize(9.5f);
                                section.Item().Text($"{(f.SubmittedByUser?.Name ?? _t["Anonymous"].Value)} - {f.CreatedAt:dd MMM yyyy, h:mm tt}").FontSize(8).FontColor(Colors.Grey.Medium);
                                section.Item().Text(f.Message).FontSize(8.5f);
                                if (f.Images.Any())
                                    section.Item().Text($"({f.Images.Count} {_t["photo(s) attached - view in the app"].Value})").FontSize(8).Italic().FontColor(Colors.Grey.Medium);
                            }
                        });
                    });

                    page.Footer().Column(col =>
                    {
                        col.Item().Height(0.5f).Background(Colors.Grey.Lighten2);
                        col.Item().PaddingTop(4).Row(row =>
                        {
                            row.RelativeItem().Text(_t["Sport Facility Hub - Confidential"].Value).FontSize(7.5f).FontColor(Colors.Grey.Medium);
                            row.RelativeItem().AlignRight().Text(x =>
                            {
                                x.DefaultTextStyle(y => y.FontSize(7.5f).FontColor(Colors.Grey.Medium));
                                x.Span(_t["Page"].Value + " ");
                                x.CurrentPageNumber();
                                x.Span(" " + _t["of"].Value + " ");
                                x.TotalPages();
                            });
                        });
                    });
                });
            });

            return document.GeneratePdf();
        }

        private void SectionHeading(QuestPDF.Fluent.ColumnDescriptor section, string title)
        {
            section.Item().Text(title).FontSize(13).Bold().FontColor(Colors.Grey.Darken3);
            section.Item().PaddingTop(1).PaddingBottom(4).Height(1).Background(Colors.Grey.Lighten2);
        }

        private void TableHeaderRow(QuestPDF.Fluent.TableDescriptor table, params string[] headers)
        {
            table.Header(h =>
            {
                foreach (var text in headers)
                    h.Cell().Background(Colors.Grey.Darken1).Padding(4).Text(text).Bold().FontColor(Colors.White).FontSize(9);
            });
        }

        private void SummaryCard(QuestPDF.Fluent.RowDescriptor row, string label, string value)
        {
            row.RelativeItem().Border(1).BorderColor(Colors.Grey.Lighten2).Padding(8).Column(card =>
            {
                card.Item().Text(label).FontSize(8).FontColor(Colors.Grey.Medium);
                card.Item().Text(value).FontSize(16).Bold().FontColor(Colors.Blue.Darken2);
            });
        }
    }
}
