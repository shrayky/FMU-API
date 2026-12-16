function toInt(value) {
    const parsed = parseInt(value, 10);
    return Number.isNaN(parsed) ? 0 : parsed;
}

export function missingProductGroups(defaults, takenAtolCodes) {
    const taken = new Set((takenAtolCodes || []).map(toInt).filter((code) => code));

    return (defaults || [])
        .filter((row) => {
            const atolCode = toInt(row?.atolCode);
            const trueApiGroupId = toInt(row?.trueApiGroupId);
            return atolCode && trueApiGroupId && !taken.has(atolCode);
        })
        .slice()
        .sort((left, right) => toInt(left.atolCode) - toInt(right.atolCode));
}
