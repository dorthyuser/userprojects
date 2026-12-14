const hotelsModel = require('../models/hotelsModel');

const maskError = () => ({ code: 'INTERNAL_SERVER_ERROR', message: 'Unexpected error' });

exports.searchHotels = async (req, res) => {
  try {
    const result = await hotelsModel.searchHotels(req.query);
    return res.status(200).json(result);
  } catch (error) {
    console.error(' Failed', { error: 'Hotel search failed' });
    return res.status(500).json({ error: maskError() });
  }
};
