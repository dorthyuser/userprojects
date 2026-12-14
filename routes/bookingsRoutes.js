const express = require('express');
const bookingsController = require('../controllers/bookingsController');

const router = express.Router();

try {
  router.post('/', bookingsController.createBooking);
  router.get('/:bookingId', bookingsController.getBookingById);
  router.post('/:bookingId/cancel', bookingsController.cancelBooking);
  console.log(' Connected');
} catch (error) {
  console.error(' Failed', { error: error && error.message ? error.message : 'Bookings routes failure' });
}

module.exports = router;
