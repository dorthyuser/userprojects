const bookingsModel = require('../models/bookingsModel');

const maskError = () => ({ code: 'INTERNAL_SERVER_ERROR', message: 'Unexpected error' });

exports.createBooking = async (req, res) => {
  try {
    const idempotencyKey = req.header('Idempotency-Key') || req.body.idempotencyKey;
    const result = await bookingsModel.createBooking({ ...req.body, idempotencyKey });
    return res.status(201).json(result);
  } catch (error) {
    console.error(' Failed', { error: 'Booking creation failed' });
    const status = error && error.statusCode ? error.statusCode : 500;
    return res.status(status).json({ error: maskError() });
  }
};

exports.getBookingById = async (req, res) => {
  try {
    const result = await bookingsModel.getBookingById(req.params.bookingId);
    if (!result) return res.status(404).json({ error: { code: 'NOT_FOUND', message: 'Resource not found' } });
    return res.status(200).json(result);
  } catch (error) {
    console.error(' Failed', { error: 'Booking retrieval failed' });
    return res.status(500).json({ error: maskError() });
  }
};

exports.cancelBooking = async (req, res) => {
  try {
    const result = await bookingsModel.cancelBooking(req.params.bookingId, req.body || {});
    if (!result) return res.status(404).json({ error: { code: 'NOT_FOUND', message: 'Resource not found' } });
    return res.status(200).json(result);
  } catch (error) {
    console.error(' Failed', { error: 'Booking cancellation failed' });
    const status = error && error.statusCode ? error.statusCode : 500;
    return res.status(status).json({ error: maskError() });
  }
};
