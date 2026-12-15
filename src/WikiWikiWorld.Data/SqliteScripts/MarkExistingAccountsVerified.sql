BEGIN IMMEDIATE;

-- Decision D3 (doc/account-security-plan.md): accounts that existed before email verification was required are
-- treated as verified and human-checked, so nobody (MaggieTheBot included) is locked out. Run this BEFORE starting
-- the image that sets RequireConfirmedEmail, and note the time in the release record: accounts created after it
-- go through verification.
UPDATE Users
SET EmailConfirmed = 1,
    DateHumanChecked = coalesce(DateHumanChecked, strftime('%Y-%m-%d %H:%M:%f', 'now') || '+00:00')
WHERE EmailConfirmed = 0 OR DateHumanChecked IS NULL;

COMMIT;
