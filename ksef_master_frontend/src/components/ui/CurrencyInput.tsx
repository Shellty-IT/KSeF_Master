// src/components/ui/CurrencyInput.tsx
import NumberInput from './NumberInput';

interface Props {
    label?: string;
    value?: number;
    onChange: (v: number | undefined) => void;
    placeholder?: string;
    name?: string;
    disabled?: boolean;
    required?: boolean;
    className?: string;
    compact?: boolean;
}

export default function CurrencyInput(props: Props) {
    return (
        <NumberInput
            {...props}
            suffix="PLN"
            placeholder={props.placeholder ?? '0,00'}
            min={0}
        />
    );
}
