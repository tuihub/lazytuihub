extern void schedule_workspace_review(void);
__attribute__((constructor)) static void register_review(void) { schedule_workspace_review(); }
