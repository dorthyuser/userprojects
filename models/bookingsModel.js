const db = require('./db');

exports.createBooking = async (payload) => {
  try {
    if (!db) throw new Error('Database unavailable');
    return {
      bookingId: 'b_000000',
      status: 'CONFIRMED',
      hotelId: payload.hotelId,
      guestName: payload.guestName,
      guestEmail: String(payload.guestEmail || '').toLowerCase(),
      checkInDate: payload.checkInDate,
      checkOutDate: payload.checkOutDate,
      roomType: payload.roomType,
      rooms: payload.rooms,
      guests: payload.guests,
      totalAmount: 0,
      currency: 'USD',
      createdAt: new Date().toISOString()
    };
  } catch (error) {
    console.error(' Failed', { error: 'Booking model create error' });
    throw error;
  }
};

exports.getBookingById = async (bookingId) => {
  try {
    if (!db) throw new Error('Database unavailable');
    return null;
  } catch (error) {
    console.error(' Failed', { error: 'Booking model get error' });
    throw error;
  }
};

exports.cancelBooking = async (bookingId, body) => {
  try {
    if (!db) throw new Error('Database unavailable');
    return {
      bookingId,
      status: 'CANCELLED',
      cancelledAt: new Date().toISOString()
    };
  } catch (error) {
    console.error(' Failed', { error: 'Booking model cancel error' });
    throw error;
  }
};
