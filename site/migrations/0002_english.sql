-- English bot: conversation language, dollar amounts, and whether the client sent a receipt.
ALTER TABLE orders ADD COLUMN lang TEXT NOT NULL DEFAULT 'uk';   -- language of the conversation when the order was placed
ALTER TABLE orders ADD COLUMN amount_usd INTEGER NOT NULL DEFAULT 0;  -- English orders: $ price, payment arranged by the owner
ALTER TABLE orders ADD COLUMN receipt_msg INTEGER;               -- client's receipt message, when the jar was paid
ALTER TABLE chats ADD COLUMN lang TEXT;                          -- uk, en, or null until known
