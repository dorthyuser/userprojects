module.exports = (req, res, next) => {
  try {
    const safeLog = {
      requestId: req.headers['x-request-id'] || null,
      correlationId: req.headers['x-correlation-id'] || null,
      processingStep: 'received',
      status: 'success'
    };
    console.log(' Connected', safeLog);
    next();
  } catch (error) {
    console.error(' Failed', { error: error && error.message ? error.message : 'Logging middleware failure' });
    next();
  }
};
