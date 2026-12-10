#ifndef LIFO_STACK_INCLUDED
#define LIFO_STACK_INCLUDED

// Both buffers are bound to the same buffer in C#
AppendStructuredBuffer<uint> free_indices; // For Push
ConsumeStructuredBuffer<uint> free_indices_cons; // For Pop

// Push a value onto the stack (LIFO)
void Push(uint value)
{
    free_indices.Append(value);
}

// Pop a value from the stack
uint Pop()
{
    uint index = free_indices_cons.Consume();
    return index;
}

#endif // LIFO_STACK_INCLUDED