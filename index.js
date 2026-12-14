const express = require('express');
const cors = require('cors');
const dotenv = require('dotenv');
const routes = require('./routes');

dotenv.config();

const app = express();
const PORT = process.env.PORT || 8080;

try {
  app.use(cors({ origin: '*', methods: ['GET', 'POST', 'PUT', 'PATCH', 'DELETE', 'OPTIONS'] }));
  app.use(express.json({ limit: '1mb' }));
  app.use(express.urlencoded({ extended: true }));
  app.use('/api', routes);
  app.get('/health', (req, res) => res.status(200).json({ status: 'ok' }));
  app.use((err, req, res, next) => {
    console.error(' Failed', { error: 'Internal server error' });
    res.status(500).json({ error: { code: 'INTERNAL_SERVER_ERROR', message: 'Unexpected error' } });
  });
  app.listen(PORT, () => console.log(' Connected'));
} catch (error) {
  console.error(' Failed', { error: error && error.message ? error.message : 'Startup failure' });
}
