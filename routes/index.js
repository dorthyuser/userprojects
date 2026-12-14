const express = require('express');
const hotelsRoutes = require('./hotelsRoutes');
const bookingsRoutes = require('./bookingsRoutes');

const router = express.Router();

try {
  router.use('/hotels', hotelsRoutes);
  router.use('/bookings', bookingsRoutes);
  console.log(' Connected');
} catch (error) {
  console.error(' Failed', { error: error && error.message ? error.message : 'Routes initialization failure' });
}

module.exports = router;
