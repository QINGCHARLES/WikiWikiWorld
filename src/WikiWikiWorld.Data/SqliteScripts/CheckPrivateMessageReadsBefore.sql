SELECT EXISTS (SELECT 1 FROM pragma_table_info('PrivateConversationParticipants') WHERE name = 'UserId')
   AND NOT EXISTS (SELECT 1 FROM pragma_table_info('PrivateConversationParticipants') WHERE name = 'LastReadMessageId');
