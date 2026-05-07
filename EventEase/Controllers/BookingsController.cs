using EventEase.Data;
using EventEase.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using System.Diagnostics;

namespace EventEase.Controllers
{
    public class BookingsController : Controller
    {
        private readonly EventEaseContext _context;

        public BookingsController(EventEaseContext context)
        {
            _context = context;
        }

        // GET: Bookings
        public async Task<IActionResult> Index(string? searchString)
        {
            ViewData["CurrentFilter"] = searchString;

            var bookings = _context.Bookings
                .Include(b => b.Event)
                .Include(b => b.Venue)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(searchString))
            {
                if (int.TryParse(searchString, out int bookingId))
                {
                    bookings = bookings.Where(b =>
                        b.BookingId == bookingId ||
                        b.BookingReference.Contains(searchString) ||
                        b.Event!.Name.Contains(searchString));
                }
                else
                {
                    bookings = bookings.Where(b =>
                        b.BookingReference.Contains(searchString) ||
                        b.Event!.Name.Contains(searchString));
                }
            }

            return View(await bookings.OrderBy(b => b.BookingDate).ToListAsync());
        }

        // GET: Bookings/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var booking = await _context.Bookings
                .Include(b => b.Event)
                .Include(b => b.Venue)
                .FirstOrDefaultAsync(m => m.BookingId == id);

            if (booking == null)
            {
                return NotFound();
            }

            return View(booking);
        }

        // GET: Bookings/Create
        public async Task<IActionResult> Create()
        {
            await PopulateDropDownsAsync();
            return View();
        }

        // POST: Bookings/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("BookingId,BookingReference,VenueId,EventId,BookingDate")] Booking booking)
        {
            await ValidateBookingAsync(booking);

            if (ModelState.IsValid)
            {
                try
                {
                    _context.Add(booking);
                    await _context.SaveChangesAsync();

                    TempData["SuccessMessage"] = "Booking created successfully.";
                    return RedirectToAction(nameof(Index));
                }
                catch (DbUpdateException)
                {
                    ModelState.AddModelError("BookingReference", "This booking reference already exists. Please enter a unique booking reference.");
                }
            }

            await PopulateDropDownsAsync(booking.EventId, booking.VenueId);
            return View(booking);
        }

        // GET: Bookings/Edit/5
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var booking = await _context.Bookings.FindAsync(id);

            if (booking == null)
            {
                return NotFound();
            }

            await PopulateDropDownsAsync(booking.EventId, booking.VenueId);
            return View(booking);
        }

        // POST: Bookings/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, [Bind("BookingId,BookingReference,VenueId,EventId,BookingDate")] Booking booking)
        {
            if (id != booking.BookingId)
            {
                return NotFound();
            }

            await ValidateBookingAsync(booking);

            if (ModelState.IsValid)
            {
                try
                {
                    _context.Update(booking);
                    await _context.SaveChangesAsync();

                    TempData["SuccessMessage"] = "Booking updated successfully.";
                    return RedirectToAction(nameof(Index));
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!BookingExists(booking.BookingId))
                    {
                        return NotFound();
                    }

                    throw;
                }
                catch (DbUpdateException)
                {
                    ModelState.AddModelError("BookingReference", "This booking reference already exists. Please enter a unique booking reference.");
                }
            }

            await PopulateDropDownsAsync(booking.EventId, booking.VenueId);
            return View(booking);
        }

        // GET: Bookings/Delete/5
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var booking = await _context.Bookings
                .Include(b => b.Event)
                .Include(b => b.Venue)
                .FirstOrDefaultAsync(m => m.BookingId == id);

            if (booking == null)
            {
                return NotFound();
            }

            return View(booking);
        }

        // POST: Bookings/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var booking = await _context.Bookings.FindAsync(id);

            if (booking != null)
            {
                _context.Bookings.Remove(booking);
                await _context.SaveChangesAsync();

                TempData["SuccessMessage"] = "Booking deleted successfully.";
            }

            return RedirectToAction(nameof(Index));
        }

        private async Task PopulateDropDownsAsync(int? selectedEventId = null, int? selectedVenueId = null)
        {
            ViewData["EventId"] = new SelectList(
                await _context.Events.OrderBy(e => e.Name).ToListAsync(),
                "EventId",
                "Name",
                selectedEventId);

            ViewData["VenueId"] = new SelectList(
                await _context.Venues.OrderBy(v => v.Name).ToListAsync(),
                "VenueId",
                "Name",
                selectedVenueId);
        }

        private async Task ValidateBookingAsync(Booking booking)
        {
            var selectedEvent = await _context.Events
                .AsNoTracking()
                .FirstOrDefaultAsync(e => e.EventId == booking.EventId);

            var selectedVenue = await _context.Venues
                .AsNoTracking()
                .FirstOrDefaultAsync(v => v.VenueId == booking.VenueId);

            if (selectedEvent == null)
            {
                ModelState.AddModelError("EventId", "Please select a valid event.");
                return;
            }

            if (selectedVenue == null)
            {
                ModelState.AddModelError("VenueId", "Please select a valid venue.");
                return;
            }

            if (selectedEvent.EndDate <= selectedEvent.StartDate)
            {
                ModelState.AddModelError("EventId", "The selected event must have an end date after the start date.");
                return;
            }

            var existingBookings = await _context.Bookings
                .AsNoTracking()
                .Include(b => b.Event)
                .Where(b =>
                    b.BookingId != booking.BookingId &&
                    b.VenueId == booking.VenueId)
                .ToListAsync();

            var newStart = selectedEvent.StartDate;
            var newEnd = selectedEvent.EndDate;

            var hasConflict = existingBookings.Any(existingBooking =>
            {
                bool sameVenueSameEvent =
                    existingBooking.VenueId == booking.VenueId &&
                    existingBooking.EventId == booking.EventId;

                bool sameVenueSameBookingDate =
                    existingBooking.VenueId == booking.VenueId &&
                    existingBooking.BookingDate == booking.BookingDate;

                if (existingBooking.Event == null)
                {
                    return sameVenueSameEvent || sameVenueSameBookingDate;
                }

                var existingStart = existingBooking.Event.StartDate;
                var existingEnd = existingBooking.Event.EndDate;

                bool eventTimesOverlap =
                    newStart < existingEnd &&
                    newEnd > existingStart;

                return sameVenueSameEvent || sameVenueSameBookingDate || eventTimesOverlap;
            });

            if (hasConflict)
            {
                ModelState.AddModelError("", "Double booking is not allowed. This venue is already booked for the selected event date/time. Please choose another venue or event.");
            }
        }

        private bool BookingExists(int id)
        {
            return _context.Bookings.Any(e => e.BookingId == id);
        }
    }
}



