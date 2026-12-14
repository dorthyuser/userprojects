module.exports = (err, req, res, next) => {
  try {
    console.error(' Failed', { error: 'Request processing failed' });
    return res.status(500).json({ error: { code: 'INTERNAL_SERVER_ERROR', message: 'Unexpected error' } });
  } catch (error) {
    console.error(' Failed', { error: error && error.message ? error.message : 'Middleware failure' });
    return res.status(500).json({ error: { code: 'INTERNAL_SERVER_ERROR', message: 'Unexpected error' } });
  }
};
