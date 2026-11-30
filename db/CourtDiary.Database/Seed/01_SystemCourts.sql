-- System court list (UserId NULL). Users add their own custom courts on top.
MERGE dbo.Courts AS t
USING (VALUES
    (N'Madras High Court',                         1, N'Chennai',     N'Tamil Nadu'),
    (N'Madras High Court, Madurai Bench',          1, N'Madurai',     N'Tamil Nadu'),
    (N'Bombay High Court',                         1, N'Mumbai',      N'Maharashtra'),
    (N'Delhi High Court',                          1, N'New Delhi',   N'Delhi'),
    (N'Karnataka High Court',                      1, N'Bengaluru',   N'Karnataka'),
    (N'Kerala High Court',                         1, N'Ernakulam',   N'Kerala'),
    (N'Principal District Court, Chennai',         2, N'Chennai',     N'Tamil Nadu'),
    (N'Principal District Court, Madurai',         2, N'Madurai',     N'Tamil Nadu'),
    (N'Principal District Court, Coimbatore',      2, N'Coimbatore',  N'Tamil Nadu'),
    (N'Principal Sessions Court, Chennai',         3, N'Chennai',     N'Tamil Nadu'),
    (N'City Civil Court, Chennai',                 4, N'Chennai',     N'Tamil Nadu'),
    (N'Chief Metropolitan Magistrate Court, Egmore', 5, N'Chennai',   N'Tamil Nadu'),
    (N'Family Court, Chennai',                     6, N'Chennai',     N'Tamil Nadu'),
    (N'District Consumer Commission, Chennai (North)', 7, N'Chennai', N'Tamil Nadu'),
    (N'National Company Law Tribunal, Chennai',    8, N'Chennai',     N'Tamil Nadu'),
    (N'Debts Recovery Tribunal, Chennai',          8, N'Chennai',     N'Tamil Nadu')
) AS s (Name, CourtType, District, State)
ON t.UserId IS NULL AND t.Name = s.Name
WHEN NOT MATCHED THEN
    INSERT (UserId, Name, CourtType, District, State) VALUES (NULL, s.Name, s.CourtType, s.District, s.State);
GO
