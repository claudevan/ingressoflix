-- Ativa extensão pg_trgm para fuzzy search
-- Deve ser executado antes das migrations do EF Core
CREATE EXTENSION IF NOT EXISTS pg_trgm;
CREATE EXTENSION IF NOT EXISTS unaccent;

