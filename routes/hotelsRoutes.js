const express = require('express');
const hotelsController = require('../controllers/hotelsController');

const router = express.Router();

try {
  router.get('/', hotelsController.searchHotels);
  console.log(' Connected');
} catch (error) {
  console.error(' Failed', { error: error && error.message ? error.message : 'Hotels routes failure' });
}

module.exports = router;
