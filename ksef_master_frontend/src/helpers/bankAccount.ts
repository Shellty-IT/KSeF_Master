const BANK_ACCOUNT_LENGTH = 26;

export function isValidBankAccount(account: string | undefined): boolean {
    return (account ?? '').replace(/[^0-9]/g, '').length === BANK_ACCOUNT_LENGTH;
}
