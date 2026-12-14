const { Pool } = require('pg');

try {
  const pool = new Pool({
    host: process.env.POSTGRESQL_HOST,
    port: Number(process.env.POSTGRESQL_PORT || 5432),
    database: process.env.POSTGRESQL_DATABASE,
    user: process.env.POSTGRESQL_USER || process.env.POSTGRESQL_USERNAME,
    password: process.env.POSTGRESQL_PASSWORD,
    ssl: process.env.POSTGRESQL_SSL_MODE === 'require' ? { rejectUnauthorized: false } : false
  });
  console.log(' Connected');
  module.exports = pool;
} catch (error) {
  console.error(' Failed', { error: error && error.message ? error.message : 'Database initialization failure' });
  module.exports = null;
}
