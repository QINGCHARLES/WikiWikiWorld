SELECT EXISTS (SELECT 1 FROM pragma_table_info('PrivateConversationParticipants')
               WHERE name = 'LastReadMessageId' AND type = 'INTEGER' AND "notnull" = 0 AND dflt_value IS NULL);
