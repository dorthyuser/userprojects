const db = require('./db');

exports.searchHotels = async (query) => {
  try {
    if (!db) throw new Error('Database unavailable');
    return { data: [], page: 1, pageSize: 20, totalItems: 0, totalPages: 0 };
  } catch (error) {
    console.error(' Failed', { error: 'Hotel model error' });
    throw error;
  }
};
