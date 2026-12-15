SELECT NOT EXISTS (SELECT 1 FROM Users WHERE EmailConfirmed = 0 OR DateHumanChecked IS NULL);
